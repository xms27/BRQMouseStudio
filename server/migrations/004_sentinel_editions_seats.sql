ALTER TABLE licenses
 ADD COLUMN expires_at DATETIME(3) NULL,
 ADD KEY idx_license_expiry (product_code, expires_at);

CREATE TABLE license_devices (
 license_id BIGINT UNSIGNED NOT NULL,
 device_hash CHAR(64) NOT NULL,
 activated_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
 PRIMARY KEY (license_id, device_hash),
 KEY idx_license_device_hash (device_hash),
 CONSTRAINT fk_license_devices_license FOREIGN KEY (license_id) REFERENCES licenses(id) ON DELETE CASCADE
) ENGINE=InnoDB;

UPDATE licenses
 SET plan_code=CASE plan_code
   WHEN 'basic' THEN 'starter'
   WHEN 'plus' THEN 'pro'
   WHEN 'business' THEN 'ultimate'
   ELSE plan_code
 END
 WHERE product_code='file-sentinel' AND plan_code IN ('basic','plus','business');

INSERT IGNORE INTO license_devices(license_id,device_hash,activated_at)
 SELECT id,device_hash,COALESCE(activated_at,UTC_TIMESTAMP(3))
 FROM licenses
 WHERE product_code='file-sentinel' AND device_hash IS NOT NULL;

UPDATE licenses
 SET expires_at=DATE_ADD(activated_at, INTERVAL CASE WHEN plan_code='free-trial' THEN 7 ELSE 39 END DAY)
 WHERE product_code='file-sentinel' AND activated_at IS NOT NULL AND expires_at IS NULL;
