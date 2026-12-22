import { sha256, normalizeCode, issueToken, checkToken } from './crypto.js';

const CODE_PATTERN = /^BRQ-[23456789ABCDEFGHJKLMNPQRSTUVWXYZ]{4}(?:-[23456789ABCDEFGHJKLMNPQRSTUVWXYZ]{4}){2}$/;
const DEVICE_PATTERN = /^[a-f0-9]{64}$/i;
const PRODUCTS = new Set(['mouse-studio', 'file-sentinel']);
export const SENTINEL_PLANS = Object.freeze({
  'free-trial': Object.freeze({ days: 7, devices: 1, priceSar: 0 }),
  starter: Object.freeze({ days: 39, devices: 1, priceSar: 99 }),
  pro: Object.freeze({ days: 39, devices: 2, priceSar: 99 }),
  ultimate: Object.freeze({ days: 39, devices: 3, priceSar: 99 }),
});

export function createLicenseService({ pool, privateKey, jwk, tokenDays = 30, clock = () => new Date() }) {
  async function log(ip, outcome) {
    const ipHash = sha256(ip || 'unknown');
    try {
      await pool.execute('INSERT INTO license_attempts(ip_hash,outcome) VALUES(?,?)', [ipHash, outcome]);
      await pool.execute('DELETE FROM license_attempts WHERE created_at < UTC_TIMESTAMP() - INTERVAL 30 DAY');
    } catch { /* Audit failure must not reveal activation codes or database details. */ }
  }
  const issue = (id, deviceHash, productCode, planCode, expiresAt = null, bundle = false) => issueToken(
    privateKey, id, deviceHash, tokenDays,
    bundle ? productCode : productCode === 'file-sentinel' ? 'file-sentinel' : null,
    bundle || productCode === 'file-sentinel' ? planCode : null,
    expiresAt,
    bundle,
  );
  const asDate = value => value instanceof Date ? value : new Date(value);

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
        const [sharedRows] = await conn.execute('SELECT id,status,plan_code,activated_at,expires_at FROM license_subscriptions WHERE code_hash=? FOR UPDATE', [sha256(normalized)]);
        if (sharedRows.length) {
          const subscription = sharedRows[0];
          const plan = SENTINEL_PLANS[subscription.plan_code];
          if (subscription.status !== 'active' || !plan) {
            await conn.rollback(); await log(ip, 'invalid'); return { status: 403, body: { ok: false, error: 'license_unavailable' } };
          }
          if (subscription.plan_code === 'free-trial' && productCode !== 'file-sentinel') {
            await conn.rollback(); await log(ip, 'invalid'); return { status: 403, body: { ok: false, error: 'product_not_in_trial' } };
          }
          const fingerprint = deviceHash.toLowerCase();
          let expiresAt = subscription.expires_at ? asDate(subscription.expires_at) : null;
          if (expiresAt && expiresAt <= clock()) {
            await conn.rollback(); await log(ip, 'disabled'); return { status: 403, body: { ok: false, error: 'license_expired' } };
          }
          const [bound] = await conn.execute('SELECT device_hash FROM subscription_devices WHERE subscription_id=? AND product_code=? FOR UPDATE', [subscription.id, productCode]);
          const sameDevice = bound.some(item => item.device_hash.toLowerCase() === fingerprint);
          if (!sameDevice && bound.length >= plan.devices) {
            await conn.rollback(); await log(ip, 'device_mismatch'); return { status: 403, body: { ok: false, error: 'device_limit_reached', maxDevices: plan.devices } };
          }
          if (!sameDevice) await conn.execute('INSERT INTO subscription_devices(subscription_id,product_code,device_hash) VALUES(?,?,?)', [subscription.id, productCode, fingerprint]);
          const activatedAt = subscription.activated_at ? asDate(subscription.activated_at) : clock();
          expiresAt ??= new Date(activatedAt.getTime() + plan.days * 86400000);
          await conn.execute('UPDATE license_subscriptions SET activated_at=COALESCE(activated_at,?),expires_at=COALESCE(expires_at,?),last_verified_at=? WHERE id=? AND status=\'active\'', [activatedAt, expiresAt, clock(), subscription.id]);
          await conn.commit(); await log(ip, 'success');
          return { status: 200, body: { ok: true, token: await issue(subscription.id, fingerprint, productCode, subscription.plan_code, expiresAt, true), publicKey: jwk, expiresAt: expiresAt.toISOString(), product: productCode, plan: subscription.plan_code, maxDevices: plan.devices, sharedSubscription: true } };
        }
        const [rows] = await conn.execute('SELECT id,status,device_hash,product_code,plan_code,activated_at,expires_at FROM licenses WHERE code_hash=? FOR UPDATE', [sha256(normalized)]);
        if (!rows.length || rows[0].status !== 'active' || rows[0].product_code !== productCode) {
          await conn.rollback(); await log(ip, 'invalid');
          return { status: 403, body: { ok: false, error: 'license_unavailable' } };
        }
        const license = rows[0];
        const plan = productCode === 'file-sentinel' ? SENTINEL_PLANS[license.plan_code] : null;
        if (productCode === 'file-sentinel' && !plan) {
          await conn.rollback(); await log(ip, 'invalid'); return { status: 403, body: { ok: false, error: 'invalid_plan' } };
        }
        const fingerprint = deviceHash.toLowerCase();
        let expiresAt = license.expires_at ? asDate(license.expires_at) : null;
        if (productCode === 'file-sentinel' && expiresAt && expiresAt <= clock()) {
          await conn.rollback(); await log(ip, 'disabled'); return { status: 403, body: { ok: false, error: 'license_expired' } };
        }
        if (productCode === 'file-sentinel') {
          const [bound] = await conn.execute('SELECT device_hash FROM license_devices WHERE license_id=? FOR UPDATE', [license.id]);
          const sameDevice = bound.some(item => item.device_hash.toLowerCase() === fingerprint);
          if (!sameDevice && bound.length >= plan.devices) {
            await conn.rollback(); await log(ip, 'device_mismatch');
            return { status: 403, body: { ok: false, error: 'device_limit_reached', maxDevices: plan.devices } };
          }
          if (!sameDevice) await conn.execute('INSERT INTO license_devices(license_id,device_hash) VALUES(?,?)', [license.id, fingerprint]);
          const activatedAt = license.activated_at ? asDate(license.activated_at) : clock();
          expiresAt ??= new Date(activatedAt.getTime() + plan.days * 86400000);
          await conn.execute('UPDATE licenses SET device_hash=COALESCE(device_hash,?),activated_at=COALESCE(activated_at,?),expires_at=COALESCE(expires_at,?),last_verified_at=? WHERE id=? AND status=\'active\'', [fingerprint, activatedAt, expiresAt, clock(), license.id]);
        } else {
          if (license.device_hash && license.device_hash.toLowerCase() !== fingerprint) {
            await conn.rollback(); await log(ip, 'device_mismatch'); return { status: 403, body: { ok: false, error: 'device_mismatch' } };
          }
          await conn.execute('UPDATE licenses SET device_hash=?,activated_at=COALESCE(activated_at,?),last_verified_at=? WHERE id=? AND status=\'active\'', [fingerprint, clock(), clock(), license.id]);
          expiresAt = new Date(clock().getTime() + tokenDays * 86400000);
        }
        await conn.commit(); await log(ip, 'success');
        return { status: 200, body: { ok: true, token: await issue(license.id, fingerprint, productCode, license.plan_code, expiresAt), publicKey: jwk, expiresAt: expiresAt?.toISOString(), ...(productCode === 'file-sentinel' ? { product: productCode, plan: license.plan_code, maxDevices: plan.devices } : {}) } };
      } catch (error) { await conn.rollback(); throw error; }
      finally { conn.release(); }
    },

    async verify(token, deviceHash, productCode = 'mouse-studio') {
      if (!DEVICE_PATTERN.test(deviceHash || '') || !PRODUCTS.has(productCode)) return { status: 400, body: { ok: false, error: 'invalid_request' } };
      try {
        const fingerprint = deviceHash.toLowerCase();
        const audience = productCode === 'file-sentinel' ? 'brq-file-sentinel-client' : 'brqmouse-client';
        const claims = await checkToken(token, jwk, fingerprint, audience);
        if (claims.bundle === true) {
          const [rows] = await pool.execute('SELECT s.id,s.status,s.plan_code,s.expires_at FROM license_subscriptions s JOIN subscription_devices d ON d.subscription_id=s.id WHERE s.id=? AND d.product_code=? AND d.device_hash=?', [claims.lid, productCode, fingerprint]);
          const subscription = rows[0];
          if (!subscription || subscription.status !== 'active' || !SENTINEL_PLANS[subscription.plan_code] || claims.plan !== subscription.plan_code || claims.product !== productCode) return { status: 403, body: { ok: false, error: 'license_unavailable' } };
          const plan = SENTINEL_PLANS[subscription.plan_code];
          if (subscription.plan_code === 'free-trial' && productCode !== 'file-sentinel') return { status: 403, body: { ok: false, error: 'product_not_in_trial' } };
          const expiresAt = asDate(subscription.expires_at);
          if (!Number.isFinite(expiresAt.getTime()) || expiresAt <= clock()) return { status: 403, body: { ok: false, error: 'license_expired' } };
          const [updated] = await pool.execute('UPDATE license_subscriptions SET last_verified_at=? WHERE id=? AND status=\'active\'', [clock(), subscription.id]);
          if (updated.affectedRows !== 1) return { status: 403, body: { ok: false, error: 'license_unavailable' } };
          return { status: 200, body: { ok: true, token: await issue(subscription.id, fingerprint, productCode, subscription.plan_code, expiresAt, true), publicKey: jwk, expiresAt: expiresAt.toISOString(), product: productCode, plan: subscription.plan_code, maxDevices: plan.devices, sharedSubscription: true } };
        }
        if (productCode === 'file-sentinel' && claims.product !== 'file-sentinel') return { status: 403, body: { ok: false, error: 'invalid_token' } };
        let license;
        if (productCode === 'file-sentinel') {
          const [rows] = await pool.execute('SELECT l.id,l.product_code,l.plan_code,l.expires_at FROM licenses l JOIN license_devices d ON d.license_id=l.id WHERE l.id=? AND l.status=\'active\' AND d.device_hash=?', [claims.lid, fingerprint]);
          license = rows[0];
          if (!license || license.product_code !== productCode) return { status: 403, body: { ok: false, error: 'license_unavailable' } };
          if (!SENTINEL_PLANS[license.plan_code] || claims.plan !== license.plan_code) return { status: 403, body: { ok: false, error: 'invalid_plan' } };
          const expiresAt = asDate(license.expires_at);
          if (!Number.isFinite(expiresAt.getTime()) || expiresAt <= clock()) return { status: 403, body: { ok: false, error: 'license_expired' } };
          const [updated] = await pool.execute('UPDATE licenses SET last_verified_at=? WHERE id=? AND status=\'active\' AND product_code=?', [clock(), license.id, productCode]);
          if (updated.affectedRows !== 1) return { status: 403, body: { ok: false, error: 'license_unavailable' } };
          const plan = SENTINEL_PLANS[license.plan_code];
          return { status: 200, body: { ok: true, token: await issue(license.id, fingerprint, productCode, license.plan_code, expiresAt), publicKey: jwk, expiresAt: expiresAt.toISOString(), product: productCode, plan: license.plan_code, maxDevices: plan.devices } };
        }
        const [rows] = await pool.execute('SELECT id,product_code,plan_code FROM licenses WHERE id=? AND status=\'active\' AND device_hash=?', [claims.lid, fingerprint]);
        if (rows.length !== 1 || rows[0].product_code !== productCode) return { status: 403, body: { ok: false, error: 'license_unavailable' } };
        license = rows[0];
        const [updated] = await pool.execute('UPDATE licenses SET last_verified_at=? WHERE id=? AND status=\'active\' AND device_hash=? AND product_code=?', [clock(), license.id, fingerprint, productCode]);
        if (updated.affectedRows !== 1) return { status: 403, body: { ok: false, error: 'license_unavailable' } };
        const expiresAt = new Date(clock().getTime() + tokenDays * 86400000);
        return { status: 200, body: { ok: true, token: await issue(license.id, fingerprint, productCode, license.plan_code, expiresAt), publicKey: jwk, expiresAt: expiresAt.toISOString() } };
      } catch { return { status: 403, body: { ok: false, error: 'invalid_token' } }; }
    },
    log,
    hashCode: value => sha256(normalizeCode(value)),
  };
}
