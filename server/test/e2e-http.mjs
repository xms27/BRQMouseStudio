import assert from 'node:assert/strict';
import mysql from 'mysql2/promise';
import { createHash } from 'node:crypto';

const base = process.env.MANUS_WEBDEV_TEST_BASE_URL;
const databaseUrl = process.env.DATABASE_URL;
assert.ok(base, 'isolated test server URL is missing');
assert.ok(databaseUrl, 'isolated database URL is missing');
const code = 'BRQ-2345-6789-ABCD';
const deviceHash = 'a'.repeat(64);
const codeHash = createHash('sha256').update(code).digest();
const pool = mysql.createPool(databaseUrl);
try {
  await pool.execute('INSERT INTO licenses(code_hash) VALUES(?)', [codeHash]);
  const keyResponse = await fetch(`${base}/api/license/public-key`);
  assert.equal(keyResponse.status, 200);
  const { publicKey, algorithm, graceHours } = await keyResponse.json();
  assert.equal(algorithm, 'ES256');
  assert.equal(graceHours, 72);
  assert.ok(publicKey?.kty === 'EC');

  const activate = async (codeValue, deviceValue) => fetch(`${base}/api/license/activate`, {
    method: 'POST', headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ code: codeValue, deviceHash: deviceValue }),
  });
  const first = await activate(code, deviceHash);
  assert.equal(first.status, 200);
  const firstBody = await first.json();
  assert.ok(firstBody.token);
  assert.equal(firstBody.publicKey.kid, publicKey.kid);
  assert.equal((await activate(code, deviceHash)).status, 200, 'same device activation is idempotent');
  const mismatch = await activate(code, 'b'.repeat(64));
  assert.equal(mismatch.status, 403);
  assert.equal((await activate('BRQ-INVALID-CODE', deviceHash)).status, 400);

  const verify = async (token, fingerprint) => fetch(`${base}/api/license/verify`, {
    method: 'POST', headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ token, deviceHash: fingerprint }),
  });
  const renewed = await verify(firstBody.token, deviceHash);
  assert.equal(renewed.status, 200);
  const renewedBody = await renewed.json();
  assert.ok(renewedBody.token);
  assert.equal((await verify(firstBody.token, 'b'.repeat(64))).status, 403);

  const [rows] = await pool.execute('SELECT status,device_hash,last_verified_at FROM licenses WHERE code_hash=?', [codeHash]);
  assert.equal(rows.length, 1);
  assert.equal(rows[0].status, 'active');
  assert.equal(rows[0].device_hash, deviceHash);
  assert.ok(rows[0].last_verified_at);
  await pool.execute("UPDATE licenses SET status='disabled' WHERE code_hash=?", [codeHash]);
  assert.equal((await verify(renewedBody.token, deviceHash)).status, 403, 'disabled licenses cannot refresh tokens');
  console.log('HTTP license E2E passed: public key, activation, same-device lock, mismatch, renewal, disable.');
} finally {
  await pool.end();
}
