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
      if (sql.startsWith('UPDATE licenses SET last_verified_at')) return [{ affectedRows: 1 }];
      throw new Error(`unexpected execute ${sql}`);
    },
    async getConnection() {
      return {
        async beginTransaction() {}, async rollback() {}, async commit() {}, release() {},
        async execute(sql, args) {
          if (sql.startsWith('SELECT id,status,device_hash')) {
            const row = [...rows.values()].find(x => x.hash.equals(args[0]));
            return [[...(row ? [{ id: row.id, status: row.status, device_hash: row.device_hash }] : [])]];
          }
          if (sql.startsWith('UPDATE licenses SET device_hash')) {
            const row = rows.get(args[1]);
            row.device_hash = args[0];
            return [{ affectedRows: 1 }];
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

test('activation is same-device idempotent; different device rejected; token verifies and renews', async () => {
  const pool = fakeDb();
  const jwk = publicJwk(keyPair.privateKey);
  const service = createLicenseService({ pool, privateKey: keyPair.privateKey, jwk, tokenDays: 30 });
  pool.rows.set(1, { id: 1, status: 'active', device_hash: null, hash: sha256('BRQ-2345-6789-ABCD') });
  const code = 'BRQ-2345-6789-ABCD';
  const activation = await service.activate(code, device, '127.0.0.1');
  assert.equal(activation.status, 200);
  assert.equal((await service.activate(code, device, '127.0.0.1')).status, 200);
  assert.equal((await service.activate(code, otherDevice, '127.0.0.1')).body.error, 'device_mismatch');
  assert.equal((await checkToken(activation.body.token, jwk, device)).lid, '1');
  assert.equal((await service.verify(activation.body.token, device)).status, 200);
});
