CREATE TABLE IF NOT EXISTS license_signing_keys (
 id TINYINT UNSIGNED NOT NULL PRIMARY KEY,
 ciphertext TEXT NOT NULL,
 created_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
 CONSTRAINT chk_signing_key_singleton CHECK (id=1)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS license_rate_limits (
 bucket_start BIGINT NOT NULL,
 ip_hash BINARY(32) NOT NULL,
 hits INT UNSIGNED NOT NULL DEFAULT 0,
 PRIMARY KEY(bucket_start,ip_hash),
 KEY idx_rate_expiry(bucket_start)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS oauth_state_nonces (
 nonce_hash BINARY(32) NOT NULL PRIMARY KEY,
 expires_at DATETIME(3) NOT NULL,
 KEY idx_oauth_nonce_expiry(expires_at)
) ENGINE=InnoDB;
