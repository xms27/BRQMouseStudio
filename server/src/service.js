import { sha256, normalizeCode, issueToken, checkToken } from './crypto.js';

const CODE_PATTERN = /^BRQ-[23456789ABCDEFGHJKLMNPQRSTUVWXYZ]{4}(?:-[23456789ABCDEFGHJKLMNPQRSTUVWXYZ]{4}){2}$/;
const DEVICE_PATTERN = /^[a-f0-9]{64}$/i;
const PRODUCTS = new Set(['mouse-studio', 'file-sentinel']);
const SENTINEL_PLANS = new Set(['basic', 'plus', 'business']);

export function createLicenseService({ pool, privateKey, jwk, tokenDays = 30, clock = () => new Date() }) {
  async function log(ip, outcome) {
    const ipHash = sha256(ip || 'unknown');
    try {
      await pool.execute('INSERT INTO license_attempts(ip_hash,outcome) VALUES(?,?)', [ipHash, outcome]);
      await pool.execute('DELETE FROM license_attempts WHERE created_at < UTC_TIMESTAMP() - INTERVAL 30 DAY');
    } catch { /* Audit failure must not reveal activation codes or database details. */ }
  }
  const issue = (id, deviceHash, productCode, planCode) => issueToken(privateKey, id, deviceHash, tokenDays, productCode === 'file-sentinel' ? 'file-sentinel' : null, productCode === 'file-sentinel' ? planCode : null);

  return {
    async activate(code, deviceHash, ip, productCode = 'mouse-studio') {
      if (!DEVICE_PATTERN.test(deviceHash || '') || !PRODUCTS.has(productCode)) {
        await log(ip, 'invalid'); return { status: 400, body: { ok: false, error: 'invalid_request' } };
      }
      const normalized = normalizeCode(code);
      if (!CODE_PATTERN.test(normalized)) { await log(ip, 'invalid'); return { status: 400, body: { ok: false, error: 'invalid_code' } }; }
      const conn = await pool.getConnection();
      try {
        await conn.beginTransaction();
        const [rows] = await conn.execute('SELECT id,status,device_hash,product_code,plan_code FROM licenses WHERE code_hash=? FOR UPDATE', [sha256(normalized)]);
        if (!rows.length || rows[0].status !== 'active' || rows[0].product_code !== productCode) {
          await conn.rollback(); await log(ip, rows.length ? 'invalid' : 'invalid');
          return { status: 403, body: { ok: false, error: 'license_unavailable' } };
        }
        const license = rows[0];
        if (productCode === 'file-sentinel' && !SENTINEL_PLANS.has(license.plan_code)) {
          await conn.rollback(); await log(ip, 'invalid'); return { status: 403, body: { ok: false, error: 'invalid_plan' } };
        }
        const fingerprint = deviceHash.toLowerCase();
        if (license.device_hash && license.device_hash.toLowerCase() !== fingerprint) {
          await conn.rollback(); await log(ip, 'device_mismatch'); return { status: 403, body: { ok: false, error: 'device_mismatch' } };
        }
        await conn.execute('UPDATE licenses SET device_hash=?,activated_at=COALESCE(activated_at,UTC_TIMESTAMP(3)),last_verified_at=UTC_TIMESTAMP(3) WHERE id=? AND status=\'active\'', [fingerprint, license.id]);
        await conn.commit(); await log(ip, 'success');
        const expiresAt = new Date(clock().getTime() + tokenDays * 86400000).toISOString();
        return { status: 200, body: { ok: true, token: await issue(license.id, fingerprint, productCode, license.plan_code), publicKey: jwk, expiresAt, ...(productCode === 'file-sentinel' ? { product: productCode, plan: license.plan_code } : {}) } };
      } catch (error) { await conn.rollback(); throw error; }
      finally { conn.release(); }
    },

    async verify(token, deviceHash, productCode = 'mouse-studio') {
      if (!DEVICE_PATTERN.test(deviceHash || '') || !PRODUCTS.has(productCode)) return { status: 400, body: { ok: false, error: 'invalid_request' } };
      try {
        const fingerprint = deviceHash.toLowerCase();
        const audience = productCode === 'file-sentinel' ? 'brq-file-sentinel-client' : 'brqmouse-client';
        const claims = await checkToken(token, jwk, fingerprint, audience);
        if (productCode === 'file-sentinel' && claims.product !== 'file-sentinel') return { status: 403, body: { ok: false, error: 'invalid_token' } };
        const [rows] = await pool.execute('SELECT id,product_code,plan_code FROM licenses WHERE id=? AND status=\'active\' AND device_hash=?', [claims.lid, fingerprint]);
        if (rows.length !== 1 || rows[0].product_code !== productCode) return { status: 403, body: { ok: false, error: 'license_unavailable' } };
        const license = rows[0];
        if (productCode === 'file-sentinel' && (!SENTINEL_PLANS.has(license.plan_code) || claims.plan !== license.plan_code)) return { status: 403, body: { ok: false, error: 'invalid_plan' } };
        const [updated] = await pool.execute('UPDATE licenses SET last_verified_at=UTC_TIMESTAMP(3) WHERE id=? AND status=\'active\' AND device_hash=? AND product_code=?', [license.id, fingerprint, productCode]);
        if (updated.affectedRows !== 1) return { status: 403, body: { ok: false, error: 'license_unavailable' } };
        return { status: 200, body: { ok: true, token: await issue(license.id, fingerprint, productCode, license.plan_code), publicKey: jwk, expiresAt: new Date(clock().getTime() + tokenDays * 86400000).toISOString(), ...(productCode === 'file-sentinel' ? { product: productCode, plan: license.plan_code } : {}) } };
      } catch { return { status: 403, body: { ok: false, error: 'invalid_token' } }; }
    },
    log,
    hashCode: value => sha256(normalizeCode(value)),
  };
}
