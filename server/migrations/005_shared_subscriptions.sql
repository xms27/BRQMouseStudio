CREATE TABLE license_subscriptions (
 id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
 code_hash BINARY(32) NOT NULL UNIQUE,
 status ENUM('active','disabled') NOT NULL DEFAULT 'active',
 plan_code VARCHAR(32) NOT NULL,
 activated_at DATETIME(3) NULL,
 expires_at DATETIME(3) NULL,
 last_verified_at DATETIME(3) NULL,
 created_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
 updated_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
 KEY idx_subscription_status_expiry (status, expires_at),
 KEY idx_subscription_plan (plan_code)
) ENGINE=InnoDB;

CREATE TABLE subscription_devices (
 subscription_id BIGINT UNSIGNED NOT NULL,
 product_code VARCHAR(32) NOT NULL,
 device_hash CHAR(64) NOT NULL,
 activated_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
 PRIMARY KEY (subscription_id, product_code, device_hash),
 KEY idx_subscription_device_hash (device_hash),
 CONSTRAINT fk_subscription_devices_subscription FOREIGN KEY (subscription_id) REFERENCES license_subscriptions(id) ON DELETE CASCADE
) ENGINE=InnoDB;
