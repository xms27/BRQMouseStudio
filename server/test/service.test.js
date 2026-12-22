import test from 'node:test';
import assert from 'node:assert/strict';
import { generateKeyPairSync } from 'node:crypto';
import { createLicenseService } from '../src/service.js';
import { publicJwk, generateCode, checkToken, sha256 } from '../src/crypto.js';

function fakeDb() {
  const rows = new Map();
  return {
    rows,
    async execute(sql, args) {
      if (sql.startsWith('INSERT INTO license_attempts') || sql.startsWith('DELETE FROM license_attempts')) return [{ affectedRows: 1 }];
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
          if (sql.startsWith('SELECT id,status,device_hash,product_code,plan_code')) {
            const row = [...rows.values()].find(x => x.hash.equals(args[0]));
            return [[...(row ? [{ id: row.id, status: row.status, device_hash: row.device_hash, product_code: row.product_code, plan_code: row.plan_code }] : [])]];
          }
          if (sql.startsWith('UPDATE licenses SET device_hash')) {
            const row = rows.get(args[1]); row.device_hash = args[0]; return [{ affectedRows: 1 }];
          }
          throw new Error(`unexpected connection execute ${sql}`);
        },
      };
    },
  };
}

const keyPair = generateKeyPairSync('ec', { namedCurve: 'prime256v1' });
const device = 'a'.repeat(64);
const otherDevice = 'b'.repeat(64);

test('code format has 12 symbols over 32-symbol alphabet', () => {
  assert.match(generateCode(), /^BRQ-[23456789ABCDEFGHJKLMNPQRSTUVWXYZ]{4}(?:-[23456789ABCDEFGHJKLMNPQRSTUVWXYZ]{4}){2}$/);
});

test('Mouse Studio activation stays compatible and cannot cross into Sentinel', async () => {
  const pool = fakeDb(); const jwk = publicJwk(keyPair.privateKey);
  const service = createLicenseService({ pool, privateKey: keyPair.privateKey, jwk, tokenDays: 30 });
  pool.rows.set(1, { id: 1, status: 'active', device_hash: null, product_code: 'mouse-studio', plan_code: null, hash: sha256('BRQ-2345-6789-ABCD') });
  const code = 'BRQ-2345-6789-ABCD';
  const activation = await service.activate(code, device, '127.0.0.1');
  assert.equal(activation.status, 200);
  assert.equal((await service.activate(code, device, '127.0.0.1')).status, 200);
  assert.equal((await service.activate(code, otherDevice, '127.0.0.1')).body.error, 'device_mismatch');
  assert.equal((await checkToken(activation.body.token, jwk, device)).lid, '1');
  assert.equal((await service.verify(activation.body.token, device)).status, 200);
  assert.equal((await service.verify(activation.body.token, device, 'file-sentinel')).status, 403);
});

test('Sentinel editions issue product- and plan-bound tokens and enforce device binding', async t => {
  for (const plan of ['basic', 'plus', 'business']) await t.test(plan, async () => {
    const pool = fakeDb(); const jwk = publicJwk(keyPair.privateKey);
    const service = createLicenseService({ pool, privateKey: keyPair.privateKey, jwk, tokenDays: 30 });
    const code = `BRQ-2345-6789-${plan === 'basic' ? 'ABCD' : plan === 'plus' ? 'EFGH' : 'JKLM'}`;
    const id = plan === 'basic' ? 11 : plan === 'plus' ? 12 : 13;
    pool.rows.set(id, { id, status: 'active', device_hash: null, product_code: 'file-sentinel', plan_code: plan, hash: sha256(code) });
    const result = await service.activate(code, device, '127.0.0.1', 'file-sentinel');
    assert.equal(result.status, 200); assert.equal(result.body.product, 'file-sentinel'); assert.equal(result.body.plan, plan);
    const claims = await checkToken(result.body.token, jwk, device, 'brq-file-sentinel-client');
    assert.equal(claims.product, 'file-sentinel'); assert.equal(claims.plan, plan);
    assert.equal((await service.verify(result.body.token, device, 'file-sentinel')).status, 200);
    assert.equal((await service.verify(result.body.token, device)).status, 403);
    assert.equal((await service.activate(code, otherDevice, '127.0.0.1', 'file-sentinel')).body.error, 'device_mismatch');
  });
});

test('Sentinel rejects a Mouse Studio license and unknown plan', async () => {
  const pool = fakeDb(); const service = createLicenseService({ pool, privateKey: keyPair.privateKey, jwk: publicJwk(keyPair.privateKey) });
  const code = 'BRQ-2345-6789-ABCD';
  pool.rows.set(3, { id: 3, status: 'active', device_hash: null, product_code: 'mouse-studio', plan_code: null, hash: sha256(code) });
  assert.equal((await service.activate(code, device, '127.0.0.1', 'file-sentinel')).body.error, 'license_unavailable');
  const unknownPlanCode = 'BRQ-2345-6789-EFGH';
  pool.rows.set(4, { id: 4, status: 'active', device_hash: null, product_code: 'file-sentinel', plan_code: 'gold', hash: sha256(unknownPlanCode) });
  assert.equal((await service.activate(unknownPlanCode, device, '127.0.0.1', 'file-sentinel')).body.error, 'invalid_plan');
});
