import { config as readConfig } from './config.js';
import { createPool, migrate } from './db.js';
import { decryptPrivateKey, encryptPrivateKey, deriveEncryptionKey, generateLicenseKey } from './crypto.js';
import { createApp } from './app.js';

const config = readConfig();
const pool = createPool(config.databaseUrl);
if (process.env.RUN_MIGRATIONS === 'true') {
  await migrate(pool);
  console.log('Explicit database migration step completed.');
}

async function loadOrCreateKey() {
  const key = deriveEncryptionKey(config.jwtSecret, config.projectId);
  const conn = await pool.getConnection();
  try {
    const [rows] = await conn.execute('SELECT ciphertext FROM license_signing_keys WHERE id=1');
    if (rows.length) return decryptPrivateKey(rows[0].ciphertext, key);
    const generated = generateLicenseKey();
    const ciphertext = encryptPrivateKey(generated, key);
    await conn.execute('INSERT IGNORE INTO license_signing_keys(id,ciphertext) VALUES(1,?)', [ciphertext]);
    const [winner] = await conn.execute('SELECT ciphertext FROM license_signing_keys WHERE id=1');
    if (!winner.length) throw new Error('Signing key bootstrap failed');
    return decryptPrivateKey(winner[0].ciphertext, key);
  } finally {
    conn.release();
  }
}

const privateKey = await loadOrCreateKey();
const app = createApp({ config, pool, privateKey });
const port = Number(process.env.PORT || 3000);
app.listen(port, '0.0.0.0', () => console.log(`License API listening on ${port}`));
