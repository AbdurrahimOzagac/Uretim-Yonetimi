-- Her makineye bir sanal cihaz numarası ve simülatörün iş listesini okuduğu hesap. Tekrar çalıştırmak zararsızdır.
\set ON_ERROR_STOP on
-- Yalnızca demo veritabanında çalışır; gerçek makinelere sahte cihaz bağlanmasın.
SELECT 1 / count(*) AS "demo veritabanı" FROM demo_seed;
UPDATE machines SET device_id = 'D-' || lpad(id::text, 4, '0') WHERE device_id IS NULL;
INSERT INTO users (user_name, normalized_user_name, full_name, is_active, must_change_password, created_at, email_confirmed,
                   password_hash, security_stamp, concurrency_stamp, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count)
SELECT 'simulator', 'SIMULATOR', 'IoT simülatörü', true, false, now(), false, password_hash, gen_random_uuid(), gen_random_uuid(), false, false, true, 0
FROM users WHERE user_name = 'admin' ON CONFLICT DO NOTHING;
INSERT INTO user_roles (user_id, role_id)
SELECT u.id, r.id FROM users u JOIN roles r ON r.name = 'Operator' WHERE u.user_name = 'simulator' ON CONFLICT DO NOTHING;
