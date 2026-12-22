import express from 'express';
import cookieParser from 'cookie-parser';
import helmet from 'helmet';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { generateCode, publicJwk, sha256 } from './crypto.js';
import { oauthRouter, requireAdmin } from './oauth.js';
import { createLicenseService } from './service.js';

const csvCell = value => `"${String(value ?? '').replaceAll('"', '""')}"`;
const wrap = handler => (req, res, next) => Promise.resolve(handler(req, res, next)).catch(next);
const publicDir = fileURLToPath(new URL('../public/', import.meta.url));

export function createApp({ config, pool, privateKey }) {
  const app = express();
  app.disable('x-powered-by');
  app.set('trust proxy', 1);
  app.use(helmet({
    frameguard: false,
    contentSecurityPolicy: {
      directives: {
        defaultSrc: ["'self'"],
        baseUri: ["'none'"],
        objectSrc: ["'none'"],
        frameAncestors: ["'self'", 'https://*.manus.computer', 'https://*.manus.space'],
        scriptSrc: ["'self'"],
        styleSrc: ["'self'"],
        imgSrc: ["'self'", 'data:'],
        connectSrc: ["'self'"],
        formAction: ["'self'"],
      },
    },
  }));
  app.use(express.json({ limit: '16kb' }));
  app.use(cookieParser());

  const jwk = publicJwk(privateKey);
  const service = createLicenseService({ pool, privateKey, jwk, tokenDays: config.licenseDays });

  app.get('/_health', (_req, res) => res.status(200).type('text/plain').send('ok'));
  app.use('/api/license', wrap(async (req, res, next) => {
    try {
      const ipHash = sha256(req.ip || 'unknown');
      const minute = Math.floor(Date.now() / 60000);
      const bucket = minute * 60000;
      await pool.execute(
        'INSERT INTO license_rate_limits(bucket_start,ip_hash,hits) VALUES(?,?,1) ON DUPLICATE KEY UPDATE hits=hits+1',
        [bucket, ipHash],
      );
      const [rows] = await pool.execute(
        'SELECT hits FROM license_rate_limits WHERE bucket_start=? AND ip_hash=?',
        [bucket, ipHash],
      );
      if (rows[0]?.hits > 30) return res.status(429).json({ ok: false, error: 'rate_limited' });
      if (minute % 60 === 0) await pool.execute('DELETE FROM license_rate_limits WHERE bucket_start < ?', [(minute - 1440) * 60000]);
      return next();
    } catch {
      return res.status(503).json({ ok: false, error: 'temporarily_unavailable' });
    }
  }));

  app.get('/api/license/public-key', (_req, res) => {
    res.set('Cache-Control', 'public, max-age=300').json({ publicKey: jwk, algorithm: 'ES256', graceHours: 72 });
  });
  app.post('/api/license/activate', wrap(async (req, res) => {
    const result = await service.activate(req.body?.code, req.body?.deviceHash, req.ip);
    res.set('Cache-Control', 'no-store').status(result.status).json(result.body);
  }));
  app.post('/api/license/verify', wrap(async (req, res) => {
    const result = await service.verify(req.body?.token, req.body?.deviceHash);
    res.set('Cache-Control', 'no-store').status(result.status).json(result.body);
  }));

  app.use('/api/file-sentinel/license', wrap(async (req, res, next) => {
    try {
      const ipHash = sha256(req.ip || 'unknown');
      const minute = Math.floor(Date.now() / 60000);
      const bucket = minute * 60000;
      await pool.execute('INSERT INTO license_rate_limits(bucket_start,ip_hash,hits) VALUES(?,?,1) ON DUPLICATE KEY UPDATE hits=hits+1', [bucket, ipHash]);
      const [rows] = await pool.execute('SELECT hits FROM license_rate_limits WHERE bucket_start=? AND ip_hash=?', [bucket, ipHash]);
      if (rows[0]?.hits > 30) return res.status(429).json({ ok: false, error: 'rate_limited' });
      return next();
    } catch { return res.status(503).json({ ok: false, error: 'temporarily_unavailable' }); }
  }));
  app.post('/api/file-sentinel/license/activate', wrap(async (req, res) => {
    const result = await service.activate(req.body?.code, req.body?.deviceHash, req.ip, 'file-sentinel');
    res.set('Cache-Control', 'no-store').status(result.status).json(result.body);
  }));
  app.post('/api/file-sentinel/license/verify', wrap(async (req, res) => {
    const result = await service.verify(req.body?.token, req.body?.deviceHash, 'file-sentinel');
    res.set('Cache-Control', 'no-store').status(result.status).json(result.body);
  }));

  app.use('/api/auth', oauthRouter({ config, express, pool }));

  app.get('/admin', (_req, res) => {
    res.set('Cache-Control', 'no-store, max-age=0').sendFile(path.join(publicDir, 'index.html'));
  });
  app.use('/admin', express.static(publicDir, {
    index: false,
    fallthrough: true,
    setHeaders(res) { res.setHeader('Cache-Control', 'no-store, max-age=0'); },
  }));

  const admin = express.Router();
  admin.use(requireAdmin(config.jwtSecret, config.adminEmail));
  admin.get('/session', (req, res) => res.set('Cache-Control', 'no-store').json({ email: req.adminEmail, csrfToken: req.adminCsrf }));
  admin.use((req, res, next) => {
    if (['GET', 'HEAD', 'OPTIONS'].includes(req.method)) return next();
    if (req.get('x-csrf-token') !== req.adminCsrf) return res.status(403).json({ error: 'csrf' });
    return next();
  });

  admin.get('/overview', wrap(async (_req, res) => {
    const [rows] = await pool.execute(
      "SELECT COUNT(*) AS total, COALESCE(SUM(status='active'),0) AS active, COALESCE(SUM(status='disabled'),0) AS disabled, COALESCE(SUM(device_hash IS NULL),0) AS unassigned FROM licenses WHERE product_code=?",
      [_req.query.product === 'file-sentinel' ? 'file-sentinel' : 'mouse-studio'],
    );
    res.set('Cache-Control', 'no-store').json(rows[0] || { total: 0, active: 0, disabled: 0, unassigned: 0 });
  }));

  admin.post('/licenses/batch', wrap(async (req, res) => {
    const count = Number(req.body?.count);
    if (!Number.isInteger(count) || count < 1 || count > 500) return res.status(400).json({ error: 'count_must_be_1_to_500' });
    const productCode = req.body?.productCode === 'file-sentinel' ? 'file-sentinel' : req.body?.productCode === 'mouse-studio' || !req.body?.productCode ? 'mouse-studio' : null;
    const planCode = req.body?.planCode || null;
    if (!productCode || (productCode === 'file-sentinel' && !['basic', 'plus', 'business'].includes(planCode)) || (productCode === 'mouse-studio' && planCode !== null)) return res.status(400).json({ error: 'invalid_product_or_plan' });
    const conn = await pool.getConnection();
    const issued = [];
    try {
      await conn.beginTransaction();
      for (let i = 0; i < count; i++) {
        const code = generateCode();
        await conn.execute('INSERT INTO licenses(code_hash,product_code,plan_code) VALUES(?,?,?)', [service.hashCode(code), productCode, planCode]);
        issued.push(code);
      }
      await conn.commit();
      res.set('Cache-Control', 'no-store').json({ count: issued.length, codes: issued, warning: 'Codes shown once; store securely.' });
    } catch (error) {
      await conn.rollback();
      throw error;
    } finally {
      conn.release();
    }
  }));

  admin.get('/licenses', wrap(async (req, res) => {
    const product = req.query.product === 'file-sentinel' ? 'file-sentinel' : 'mouse-studio';
    const [rows] = await pool.execute('SELECT id,status,device_hash,activated_at,created_at,updated_at,product_code,plan_code FROM licenses WHERE product_code=? ORDER BY id DESC LIMIT 500', [product]);
    res.set('Cache-Control', 'no-store').json(rows);
  }));
  admin.patch('/licenses/:id/disable', wrap(async (req, res) => {
    const [result] = await pool.execute("UPDATE licenses SET status='disabled' WHERE id=?", [req.params.id]);
    res.json({ ok: result.affectedRows === 1 });
  }));
  admin.patch('/licenses/:id/enable', wrap(async (req, res) => {
    const [result] = await pool.execute("UPDATE licenses SET status='active' WHERE id=?", [req.params.id]);
    res.json({ ok: result.affectedRows === 1 });
  }));
  admin.post('/licenses/:id/reset', wrap(async (req, res) => {
    const [result] = await pool.execute('UPDATE licenses SET device_hash=NULL,activated_at=NULL WHERE id=?', [req.params.id]);
    res.json({ ok: result.affectedRows === 1 });
  }));
  admin.get('/licenses.csv', wrap(async (_req, res) => {
    const product = _req.query.product === 'file-sentinel' ? 'file-sentinel' : 'mouse-studio';
    const [rows] = await pool.execute('SELECT id,status,device_hash,activated_at,created_at,product_code,plan_code FROM licenses WHERE product_code=? ORDER BY id', [product]);
    const lines = ['id,status,device_hash,activated_at,created_at,product_code,plan_code', ...rows.map(row => [row.id, row.status, row.device_hash, row.activated_at, row.created_at, row.product_code, row.plan_code].map(csvCell).join(','))];
    res.set('Cache-Control', 'no-store').type('text/csv').set('Content-Disposition', 'attachment; filename="licenses.csv"').send(lines.join('\r\n'));
  }));
  admin.post('/logout', (req, res) => {
    res.clearCookie('brq_admin', { httpOnly: true, secure: true, sameSite: 'none', path: '/' });
    res.status(204).end();
  });
  app.use('/admin/api', admin);

  // Preview runs a single Node process; production serves these files via the static route table.
  const previewDir = fileURLToPath(new URL('../../dist/', import.meta.url));
  app.use(express.static(previewDir, { fallthrough: true }));
  app.get('*', (_req, res) => res.status(404).sendFile(path.join(previewDir, '404.html')));

  app.use((error, _req, res, _next) => {
    // Do not expose SQL parameters, activation codes, tokens, or credentials to clients/logs.
    res.status(500).json({ error: 'internal_error' });
  });
  return app;
}
