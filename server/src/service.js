import { sha256, normalizeCode, issueToken, checkToken } from './crypto.js';

const CODE_PATTERN = /^BRQ-[23456789ABCDEFGHJKLMNPQRSTUVWXYZ]{4}(?:-[23456789ABCDEFGHJKLMNPQRSTUVWXYZ]{4}){2}$/;
const DEVICE_PATTERN = /^[a-f0-9]{64}$/i;

export function createLicenseService({ pool, privateKey, jwk, tokenDays = 30, clock = () => new Date() }) {
  async function log(ip, outcome) {
    const ipHash = sha256(ip || 'unknown');
    try {
      await pool.execute('INSERT INTO license_attempts(ip_hash,outcome) VALUES(?,?)', [ipHash, outcome]);
      await pool.execute('DELETE FROM license_attempts WHERE created_at < UTC_TIMESTAMP() - INTERVAL 30 DAY');
    } catch {
      // A failed audit write must not reveal a license code or expose database details.
    }
  }

  return {
    async activate(code, deviceHash, ip) {
      if (!DEVICE_PATTERN.test(deviceHash || '')) {
        await log(ip, 'invalid');
        return { status: 400, body: { ok: false, error: 'invalid_request' } };
      }
      const normalized = normalizeCode(code);
      if (!CODE_PATTERN.test(normalized)) {
        await log(ip, 'invalid');
        return { status: 400, body: { ok: false, error: 'invalid_code' } };
      }

      const conn = await pool.getConnection();
      try {
        await conn.beginTransaction();
        const [rows] = await conn.execute(
          'SELECT id,status,device_hash FROM licenses WHERE code_hash=? FOR UPDATE',
          [sha256(normalized)],
        );
        if (!rows.length || rows[0].status !== 'active') {
          await conn.rollback();
          await log(ip, rows.length ? 'disabled' : 'invalid');
          return { status: 403, body: { ok: false, error: 'license_unavailable' } };
        }
        const license = rows[0];
        const fingerprint = deviceHash.toLowerCase();
        if (license.device_hash && license.device_hash.toLowerCase() !== fingerprint) {
          await conn.rollback();
          await log(ip, 'device_mismatch');
          return { status: 403, body: { ok: false, error: 'device_mismatch' } };
        }
        await conn.execute(
          'UPDATE licenses SET device_hash=?,activated_at=COALESCE(activated_at,UTC_TIMESTAMP(3)),last_verified_at=UTC_TIMESTAMP(3) WHERE id=? AND status=\'active\'',
          [fingerprint, license.id],
        );
        await conn.commit();
        await log(ip, 'success');
        const expiresAt = new Date(clock().getTime() + tokenDays * 86400000).toISOString();
        return {
          status: 200,
          body: {
            ok: true,
            token: await issueToken(privateKey, license.id, fingerprint, tokenDays),
            publicKey: jwk,
            expiresAt,
          },
        };
      } catch (error) {
        await conn.rollback();
        throw error;
      } finally {
        conn.release();
      }
    },

    async verify(token, deviceHash) {
      if (!DEVICE_PATTERN.test(deviceHash || '')) return { status: 400, body: { ok: false, error: 'invalid_request' } };
      try {
        const fingerprint = deviceHash.toLowerCase();
        const claims = await checkToken(token, jwk, fingerprint);
        const [result] = await pool.execute(
          'UPDATE licenses SET last_verified_at=UTC_TIMESTAMP(3) WHERE id=? AND status=\'active\' AND device_hash=?',
          [claims.lid, fingerprint],
        );
        if (result.affectedRows !== 1) return { status: 403, body: { ok: false, error: 'license_unavailable' } };
        return {
          status: 200,
          body: {
            ok: true,
            token: await issueToken(privateKey, claims.lid, fingerprint, tokenDays),
            publicKey: jwk,
            expiresAt: new Date(clock().getTime() + tokenDays * 86400000).toISOString(),
          },
        };
      } catch {
        return { status: 403, body: { ok: false, error: 'invalid_token' } };
      }
    },

    log,
    hashCode: value => sha256(normalizeCode(value)),
  };
}
