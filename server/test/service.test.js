import test from 'node:test';
import assert from 'node:assert/strict';
import { generateKeyPairSync } from 'node:crypto';
import { createLicenseService, SENTINEL_PLANS } from '../src/service.js';
import { publicJwk, generateCode, checkToken, sha256 } from '../src/crypto.js';

function fakeDb() {
  const rows = new Map(); const subscriptions = new Map(); const devices = new Map(); const legacyDevices = new Map();
  const addSeat = (map, key, hash) => { const list = map.get(key) || []; if (!list.includes(hash)) list.push(hash); map.set(key, list); };
  return {
    rows, subscriptions, devices, legacyDevices,
    async execute(sql, args) {
      if (sql.startsWith('INSERT INTO license_attempts') || sql.startsWith('DELETE FROM license_attempts')) return [{ affectedRows: 1 }];
      if (sql.includes('FROM license_subscriptions s JOIN subscription_devices')) {
        const sub = subscriptions.get(Number(args[0])); const list = devices.get(`${args[0]}:${args[1]}`) || [];
        return [[...(sub && sub.status === 'active' && list.includes(args[2]) ? [{ id: sub.id, status: sub.status, plan_code: sub.plan_code, expires_at: sub.expires_at }] : [])]];
      }
      if (sql.startsWith('UPDATE license_subscriptions SET last_verified_at')) return [{ affectedRows: 1 }];
      if (sql.startsWith('SELECT id,product_code,plan_code FROM licenses')) {
        const row = rows.get(Number(args[0]));
        return [[...(row && row.device_hash === args[1] ? [{ id: row.id, product_code: row.product_code, plan_code: row.plan_code }] : [])]];
      }
      if (sql.startsWith('UPDATE licenses SET last_verified_at')) return [{ affectedRows: 1 }];
      throw new Error(`unexpected execute ${sql}`);
    },
    async getConnection() {
      return {
        async beginTransaction() {}, async rollback() {}, async commit() {}, release() {},
        async execute(sql, args) {
          if (sql.startsWith('SELECT id,status,plan_code,activated_at,expires_at FROM license_subscriptions')) {
            const sub = [...subscriptions.values()].find(x => x.hash.equals(args[0]));
            return [[...(sub ? [sub] : [])]];
          }
          if (sql.startsWith('SELECT device_hash FROM subscription_devices')) {
            return [[...(devices.get(`${args[0]}:${args[1]}`) || []).map(device_hash => ({ device_hash }))]];
          }
          if (sql.startsWith('INSERT INTO subscription_devices')) {
            addSeat(devices, `${args[0]}:${args[1]}`, args[2]); return [{ affectedRows: 1 }];
          }
          if (sql.startsWith('UPDATE license_subscriptions SET activated_at')) {
            const sub = subscriptions.get(args[3]); sub.activated_at ??= args[0]; sub.expires_at ??= args[1]; return [{ affectedRows: 1 }];
          }
          if (sql.startsWith('SELECT id,status,device_hash,product_code,plan_code,activated_at,expires_at FROM licenses')) {
            const row = [...rows.values()].find(x => x.hash.equals(args[0])); return [[...(row ? [{ ...row }] : [])]];
          }
          if (sql.startsWith('SELECT device_hash FROM license_devices')) {
            return [[...(legacyDevices.get(args[0]) || []).map(device_hash => ({ device_hash }))]];
          }
          if (sql.startsWith('INSERT INTO license_devices')) {
            addSeat(legacyDevices, args[0], args[1]); return [{ affectedRows: 1 }];
          }
          if (sql.startsWith('UPDATE licenses SET device_hash=COALESCE')) {
            const row = rows.get(args[4]); row.device_hash ??= args[0]; row.activated_at ??= args[1]; row.expires_at ??= args[2]; return [{ affectedRows: 1 }];
          }
          if (sql.startsWith('UPDATE licenses SET device_hash=?')) {
            const row = rows.get(args[3]); row.device_hash = args[0]; row.activated_at ??= args[1]; return [{ affectedRows: 1 }];
          }
          throw new Error(`unexpected connection execute ${sql}`);
        },
      };
    },
  };
}

const keyPair = generateKeyPairSync('ec', { namedCurve: 'prime256v1' });
const jwk = publicJwk(keyPair.privateKey);
const device = n => (Number(n).toString(16).slice(-1).padStart(1, '0')).repeat(64);
const code = n => `BRQ-2345-6789-${n}`;

test('code format has 12 symbols over the 32-symbol alphabet', () => {
  assert.match(generateCode(), /^BRQ-[23456789ABCDEFGHJKLMNPQRSTUVWXYZ]{4}(?:-[23456789ABCDEFGHJKLMNPQRSTUVWXYZ]{4}){2}$/);
});

test('legacy Mouse Studio license remains usable and isolated from File Sentinel', async () => {
  const pool = fakeDb(); const service = createLicenseService({ pool, privateKey: keyPair.privateKey, jwk });
  pool.rows.set(1, { id: 1, status: 'active', device_hash: null, product_code: 'mouse-studio', plan_code: null, hash: sha256(code('ABCD')) });
  const activation = await service.activate(code('ABCD'), device(1), '127.0.0.1');
  assert.equal(activation.status, 200);
  assert.equal((await service.activate(code('ABCD'), device(2), '127.0.0.1')).body.error, 'device_mismatch');
  assert.equal((await checkToken(activation.body.token, jwk, device(1))).lid, '1');
  assert.equal((await service.verify(activation.body.token, device(1))).status, 200);
  assert.equal((await service.verify(activation.body.token, device(1), 'file-sentinel')).status, 403);
});

test('one paid code activates both apps and the shared expiry starts on first activation', async t => {
  for (const plan of ['starter', 'pro', 'ultimate']) await t.test(plan, async () => {
    const pool = fakeDb(); let now = new Date('2026-12-22T12:00:00.000Z');
    const service = createLicenseService({ pool, privateKey: keyPair.privateKey, jwk, clock: () => new Date(now) });
    const id = ['starter', 'pro', 'ultimate'].indexOf(plan) + 1; const activationCode = code(['EFGH', 'JKLM', 'NPQR'][id - 1]);
    pool.subscriptions.set(id, { id, status: 'active', plan_code: plan, activated_at: null, expires_at: null, hash: sha256(activationCode) });
    const mouse = await service.activate(activationCode, device(1), '127.0.0.1', 'mouse-studio');
    assert.equal(mouse.status, 200); assert.equal(mouse.body.sharedSubscription, true); assert.equal(mouse.body.plan, plan);
    const firstExpiry = new Date(mouse.body.expiresAt); assert.equal(firstExpiry.getTime() - now.getTime(), 39 * 86400000);
    now = new Date(now.getTime() + 5 * 86400000);
    const sentinel = await service.activate(activationCode, device(11), '127.0.0.1', 'file-sentinel');
    assert.equal(sentinel.status, 200); assert.equal(sentinel.body.expiresAt, mouse.body.expiresAt);
    const claims = await checkToken(sentinel.body.token, jwk, device(11), 'brq-file-sentinel-client');
    assert.equal(claims.bundle, true); assert.equal(claims.product, 'file-sentinel'); assert.equal(claims.plan, plan);
    assert.equal((await service.verify(mouse.body.token, device(1), 'mouse-studio')).status, 200);
    assert.equal((await service.verify(sentinel.body.token, device(11), 'file-sentinel')).status, 200);
  });
});

test('per-program seat limits are independent and enforced for each paid tier', async t => {
  for (const [plan, max] of Object.entries({ starter: 1, pro: 2, ultimate: 3 })) await t.test(plan, async () => {
    const pool = fakeDb(); const service = createLicenseService({ pool, privateKey: keyPair.privateKey, jwk });
    const id = max; const activationCode = code(['STUV', 'WXYZ', '2345'][max - 1]);
    pool.subscriptions.set(id, { id, status: 'active', plan_code: plan, activated_at: null, expires_at: null, hash: sha256(activationCode) });
    for (const app of ['mouse-studio', 'file-sentinel']) {
      for (let i = 0; i < max; i++) assert.equal((await service.activate(activationCode, device((app === 'mouse-studio' ? 20 : 40) + i), '127.0.0.1', app)).status, 200);
      assert.equal((await service.activate(activationCode, device((app === 'mouse-studio' ? 20 : 40) + max), '127.0.0.1', app)).body.error, 'device_limit_reached');
    }
  });
});

test('shared subscription cannot be verified or activated after its 39-day expiry', async () => {
  const pool = fakeDb(); let now = new Date();
  const service = createLicenseService({ pool, privateKey: keyPair.privateKey, jwk, clock: () => new Date(now) });
  const activationCode = code('6789');
  pool.subscriptions.set(20, { id: 20, status: 'active', plan_code: 'starter', activated_at: null, expires_at: null, hash: sha256(activationCode) });
  const activation = await service.activate(activationCode, device(6), '127.0.0.1', 'mouse-studio');
  assert.equal(activation.status, 200);
  now = new Date(now.getTime() + 40 * 86400000);
  assert.equal((await service.verify(activation.body.token, device(6), 'mouse-studio')).body.error, 'license_expired');
  assert.equal((await service.activate(activationCode, device(7), '127.0.0.1', 'file-sentinel')).body.error, 'license_expired');
});

test('free trial lasts seven days and cannot activate Mouse Studio', async () => {
  const pool = fakeDb(); const now = new Date('2026-12-22T12:00:00.000Z');
  const service = createLicenseService({ pool, privateKey: keyPair.privateKey, jwk, clock: () => now });
  pool.rows.set(9, { id: 9, status: 'active', device_hash: null, product_code: 'file-sentinel', plan_code: 'free-trial', activated_at: null, expires_at: null, hash: sha256(code('3456')) });
  assert.equal((await service.activate(code('3456'), device(5), '127.0.0.1', 'mouse-studio')).status, 403);
  const result = await service.activate(code('3456'), device(5), '127.0.0.1', 'file-sentinel');
  assert.equal(result.status, 200); assert.equal(result.body.plan, 'free-trial');
  assert.equal(new Date(result.body.expiresAt).getTime() - now.getTime(), 7 * 86400000);
  assert.deepEqual(Object.keys(SENTINEL_PLANS), ['free-trial', 'starter', 'pro', 'ultimate']);
});
