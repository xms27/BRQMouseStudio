ALTER TABLE licenses
 ADD COLUMN product_code VARCHAR(32) NOT NULL DEFAULT 'mouse-studio',
 ADD COLUMN plan_code VARCHAR(32) NULL,
 ADD KEY idx_license_product_plan (product_code, plan_code),
 ADD KEY idx_license_product_device (product_code, device_hash);
