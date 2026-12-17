CREATE TABLE IF NOT EXISTS licenses (
 id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
 code_hash BINARY(32) NOT NULL UNIQUE,
 status ENUM('active','disabled') NOT NULL DEFAULT 'active',
 device_hash CHAR(64) NULL,
 activated_at DATETIME(3) NULL,
 last_verified_at DATETIME(3) NULL,
 created_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
 updated_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
 KEY idx_license_status (status)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS license_attempts (
 id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
 ip_hash BINARY(32) NOT NULL,
 outcome ENUM('success','invalid','device_mismatch','disabled','error') NOT NULL,
 created_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
 KEY idx_attempt_ip_time (ip_hash, created_at), KEY idx_attempt_time (created_at)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS schema_migrations (
 version VARCHAR(128) NOT NULL PRIMARY KEY,
 applied_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3)
) ENGINE=InnoDB;
