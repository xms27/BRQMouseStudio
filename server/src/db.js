import mysql from 'mysql2/promise';

export function createPool(url) {
  return mysql.createPool(url, {
    waitForConnections: true,
    connectionLimit: 8,
    maxIdle: 4,
    idleTimeout: 240000,
    enableKeepAlive: true,
    timezone: 'Z',
    multipleStatements: false,
  });
}

export async function migrate(pool) {
  const connection = await pool.getConnection();
  try {
    await connection.query('CREATE TABLE IF NOT EXISTS schema_migrations (version VARCHAR(128) NOT NULL PRIMARY KEY, applied_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3)) ENGINE=InnoDB');
    for (const version of ['001_init', '002_key_rate_limit', '003_file_sentinel', '004_sentinel_editions_seats', '005_shared_subscriptions']) {
      const [rows] = await connection.execute('SELECT version FROM schema_migrations WHERE version=?', [version]);
      if (rows.length) continue;
      const fs = await import('node:fs/promises');
      const sql = await fs.readFile(new URL(`../migrations/${version}.sql`, import.meta.url), 'utf8');
      for (const statement of sql.split(';').map(part => part.trim()).filter(Boolean)) await connection.query(statement);
      await connection.execute('INSERT IGNORE INTO schema_migrations(version) VALUES(?)', [version]);
    }
  } finally {
    connection.release();
  }
}
