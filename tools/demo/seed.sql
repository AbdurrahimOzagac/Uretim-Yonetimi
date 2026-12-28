-- Demo verisi üretir: 500 makine, 10.000 ürün, 380 kullanıcı ve makine başına her vardiyada bir iş emri.
-- İlk çalıştırmada son :days günü üretir (1826 gün: yaklaşık 2 milyon iş emri, 100 milyon üretim girişi).
-- Sonraki çalıştırmalarda yalnızca son çalıştırmadan bu yana eksik kalan vardiyaları ekler.
-- Veri rastgeledir ama tutarlıdır; en sonda toplamlar karşılaştırılır.
\set ON_ERROR_STOP on
\if :{?days}
\else
  \set days 1826
\endif
-- now yalnızca betiği denerken verilir.
\if :{?now}
\else
  \set now now
\endif
SET client_min_messages = warning;
SET maintenance_work_mem = '2GB';
SET work_mem = '256MB';

-- Bu veritabanını bu betik doldurmadıysa dokunma: gerçek kayıtlara sahte veri karışmasın.
CREATE TABLE IF NOT EXISTS demo_seed (seeded_until timestamptz NOT NULL);
SELECT NOT EXISTS (SELECT 1 FROM demo_seed) AS first \gset
DO $$ BEGIN
  IF NOT EXISTS (SELECT 1 FROM demo_seed) AND EXISTS (SELECT 1 FROM machines) THEN
    RAISE EXCEPTION 'Bu veritabanında gerçek kayıtlar var, veri üretilmedi.';
  END IF;
  IF NOT EXISTS (SELECT 1 FROM users WHERE user_name = 'admin') THEN
    RAISE EXCEPTION 'Önce uygulamayı başlatın: tablolar ve admin hesabı açılışta oluşur.';
  END IF;
END $$;

BEGIN;
LOCK TABLE demo_seed;                       -- aynı anda iki kez çalışmasın
SET LOCAL session_replication_role = replica; -- hız için yabancı anahtar kontrolünü atlar
SELECT :'now'::timestamptz AS now,
       coalesce((SELECT seeded_until FROM demo_seed), date_trunc('day', :'now'::timestamptz) - :days * interval '1 day') AS since,
       (SELECT coalesce(max(id), 0) FROM work_orders) AS last_order,
       (SELECT coalesce(max(id), 0) FROM production_records) AS last_record \gset

\if :first
  SELECT setseed(0.42) \g /dev/null

  -- Demo hesaplarının şifresi admin ile aynıdır (.env içindeki ADMIN_PASSWORD).
  INSERT INTO users (user_name, normalized_user_name, full_name, is_active, must_change_password, created_at, email_confirmed,
                     password_hash, security_stamp, concurrency_stamp, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count)
  SELECT u.name, upper(u.name), u.full_name, true, false, :'since', false, a.password_hash, gen_random_uuid(), gen_random_uuid(), false, false, true, 0
  FROM users a CROSS JOIN (
    SELECT * FROM (VALUES (1, 'amir', 'Ayşe Demir'), (2, 'planlama', 'Burak Şahin'), (3, 'bakim', 'Hasan Çelik'),
                          (4, 'yonetim', 'Zeynep Arslan'), (5, 'sistem', 'Can Yıldız')) v (n, name, full_name)
    UNION ALL
    SELECT 5 + i, CASE WHEN i = 1 THEN 'operator' ELSE 'op' || lpad(i::text, 3, '0') END,
           (ARRAY['Mehmet','Ali','Fatma','Hüseyin','Emine','Murat','Elif','İbrahim','Hatice','Yusuf','Merve','Ömer','Selin','Kemal','Derya'])[1 + i % 15] || ' ' ||
           (ARRAY['Yılmaz','Kaya','Öztürk','Aydın','Doğan','Koç','Kurt','Özdemir','Aslan','Polat','Güneş','Çetin','Kılıç','Erdoğan','Tekin','Acar','Bulut','Işık','Şen','Avcı','Taş','Uçar','Eren','Sarı','Keskin'])[1 + i / 15]
    FROM generate_series(1, 374) i) u
  WHERE a.user_name = 'admin' ORDER BY u.n;
  INSERT INTO user_roles (user_id, role_id)
  SELECT u.id, r.id FROM users u JOIN roles r ON r.name = CASE u.user_name WHEN 'amir' THEN 'ShiftLead' WHEN 'planlama' THEN 'Planner'
    WHEN 'bakim' THEN 'Maintenance' WHEN 'yonetim' THEN 'Management' WHEN 'sistem' THEN 'Admin' ELSE 'Operator' END
  WHERE u.user_name <> 'admin';

  -- 460 makine çalışıyor, 25'i şu an duruyor, 15'i kullanım dışı.
  INSERT INTO machines (code, name, type_id, location, next_maintenance_date, status, created_at)
  SELECT 'MK-' || lpad(i::text, 3, '0'), (ARRAY['Hidrolik Pres','CNC Torna','Freze','Kaynak Robotu','Montaj Hattı'])[1 + i % 5] || ' ' || 1 + i / 5,
         (SELECT t.id FROM machine_types t WHERE t.name = (ARRAY['Pres','CNC','Freze','Kaynak','Montaj'])[1 + i % 5]), 'Hat ' || 1 + i % 12, (:'now'::timestamptz)::date - 5 + i % 180,
         CASE WHEN i % 33 = 7 THEN 'Passive' WHEN i % 20 = 3 THEN 'Maintenance' ELSE 'Active' END, :'since'
  FROM generate_series(1, 500) i;

  INSERT INTO product_categories (name) VALUES ('Bağlantı'), ('Aktarma'), ('Gövde'), ('Sızdırmazlık') ON CONFLICT DO NOTHING;
  INSERT INTO products (stock_code, name, category_id, unit_production_seconds, created_at)
  SELECT 'STK-' || lpad(i::text, 5, '0'),
         (ARRAY['Cıvata','Somun','Mil','Dişli','Flanş','Rulman Yatağı','Kapak','Conta'])[1 + i % 8] || ' ' || (ARRAY['M6','M8','M10','M12','Ø20','Ø32','Ø50'])[1 + i % 7] || ' - ' || i,
         (SELECT c.id FROM product_categories c WHERE c.name = (ARRAY['Bağlantı','Bağlantı','Aktarma','Aktarma','Gövde','Gövde','Gövde','Sızdırmazlık'])[1 + i % 8]),
         round((4 + 110 * power(random(), 2))::numeric, 2), :'since'
  FROM generate_series(1, 10000) i;

  -- Dolu index'e satır satır eklemek yerine index'ler en sonda tek seferde kurulur.
  CREATE TEMP TABLE saved_indexes AS
  SELECT indexrelid::regclass::text AS name, pg_get_indexdef(indexrelid) AS definition
  FROM pg_index WHERE indrelid IN ('production_records'::regclass, 'work_orders'::regclass) AND NOT indisprimary;
  SELECT 'DROP INDEX ' || name FROM saved_indexes \gexec
\endif

-- Şu an duran makineler ve ne zamandır durdukları. Sonraki çalıştırmalarda gerçek durum okunur.
CREATE TEMP TABLE stopped AS
\if :first
  SELECT id AS machine_id, status, CASE WHEN status = 'Passive' THEN 'OutOfUse' ELSE (ARRAY['Breakdown','Breakdown','Material','PlannedMaintenance','Setup'])[1 + id / 20 % 5] END AS category,
         :'now'::timestamptz - CASE WHEN status = 'Passive' THEN random() * :days / 2 * interval '1 day' ELSE (0.2 + random() * 5) * interval '1 hour' END AS at
  FROM machines WHERE status <> 'Active';
\else
  SELECT machine_id, status, category, started_at AS at FROM machine_status_changes WHERE ended_at IS NULL AND status <> 'Active';

  -- Önceki çalıştırmada devam eden işler, başladıkları vardiyanın sonunda tamamlanmış sayılır.
  CREATE TEMP TABLE finished AS
  SELECT w.id, w.machine_id, w.product_id, w.unit_production_seconds, w.target_quantity - w.produced_quantity AS quantity, r.id AS run_id,
         o.id AS user_id, o.full_name, e.day, e.shift,
         greatest(e.ends_at - interval '10 minutes', r.started_at, (SELECT max(recorded_at) FROM production_records p WHERE p.work_order_id = w.id)) AS at
  FROM work_orders w JOIN work_order_runs r ON r.work_order_id = w.id AND r.ended_at IS NULL
  JOIN users o ON o.id = coalesce(w.assigned_to_id, (SELECT min(id) FROM users WHERE user_name = 'operator'))
  CROSS JOIN LATERAL shift_windows((r.started_at - interval '1 day')::date, (r.started_at + interval '1 day')::date) e
  WHERE r.started_at >= e.starts_at AND r.started_at < e.ends_at AND e.ends_at <= :'now';
  INSERT INTO production_records (work_order_id, quantity, scrap_quantity, recorded_by_id, operator_name, recorded_at, request_id, day, shift)
  SELECT id, quantity, 0, user_id, full_name, at, uuidv7(at - clock_timestamp()), day, shift FROM finished;
  UPDATE work_orders w SET status = 'Completed', produced_quantity = target_quantity, completed_at = f.at FROM finished f WHERE f.id = w.id;
  UPDATE work_order_runs r SET ended_at = f.at, end_reason = 'Completed' FROM finished f WHERE f.run_id = r.id;

  -- Hiç başlamamış işlerin terminleri de bugüne taşınır; yoksa hepsi gecikmiş görünürdü.
  UPDATE work_orders SET due_date = due_date + ((:'now'::timestamptz)::date - (:'since'::timestamptz)::date) WHERE status = 'Pending' AND started_at IS NULL;
\endif

CREATE TEMP TABLE operators AS
SELECT row_number() OVER (ORDER BY u.id)::int AS n, u.id, u.full_name
FROM users u WHERE user_name = 'operator' OR user_name ~ '^op\d{3}$';

-- Makinenin en son ne zaman kullanıldığı. Sunumda elle yapılan işlemlerin üstüne veri yazılmaz.
CREATE TEMP TABLE busy AS
SELECT machine_id, max(until) AS until FROM (
  SELECT machine_id, max(coalesce(ended_at, 'infinity')) AS until FROM work_order_runs GROUP BY 1
  UNION ALL SELECT machine_id, started_at FROM machine_status_changes WHERE ended_at IS NULL) b GROUP BY 1;

-- Her makinenin her vardiyası bir satır: %90'ında bir iş, %3'ünde planlı bakım vardır, kalanı boştur.
CREATE TEMP TABLE slots AS
WITH picked AS (
  SELECT m.id AS machine_id, w.day, w.shift, w.starts_at, w.ends_at > :'now' AS live, random() AS usage, random() AS outcome, random() AS late,
         w.starts_at + random() * interval '12 minutes' AS started, 25200 + floor(random() * 2400) AS total, -- duruşlar dahil 7–7,7 saat
         -- Bazı makineler diğerlerinden daha yavaş, daha arızalı ve daha firelidir.
         0.78 + (m.id * 7 % 17) * 0.01 + random() * 0.05 AS speed, 0.008 + (m.id * 11 % 13) * 0.003 + random() * 0.01 AS scrap_rate,
         random() < 0.15 + (m.id * 13 % 11) * 0.05 AS stops, floor(1200 + 6000 * power(random(), 2)) AS stop_length, 0.1 + random() * 0.25 AS stop_place,
         (ARRAY['Breakdown','Breakdown','Setup','Setup','Setup','Material','NoStaff','Other'])[1 + floor(random() * 8)::int] AS stop_category,
         1 + floor(10000 * power(random(), 1.5))::int AS product_id,
         -- Operatörler dörder makineye bakar ve her hafta vardiya değiştirir.
         CASE WHEN w.ends_at > :'now' AND m.id <= 4 THEN 1
              ELSE (w.shift + (w.day - date '2020-01-06') / 7) % 3 * 124 + 1 + (m.id - 1) / 4 % 124 END AS operator
  FROM shift_windows((:'since'::timestamptz)::date - 1, (:'now'::timestamptz)::date + 1) w
  CROSS JOIN machines m
  LEFT JOIN stopped s ON s.machine_id = m.id
  LEFT JOIN busy b ON b.machine_id = m.id
  WHERE w.starts_at >= :'since' AND w.starts_at < :'now'::timestamptz - interval '15 minutes' AND m.code ~ '^MK-\d{3}$'
    AND (s.at IS NULL OR w.ends_at <= s.at) AND (b.until IS NULL OR w.starts_at >= b.until)
), worked AS (
  SELECT p.*, x.stops AS stopped, x.work, floor(p.stop_place * x.work) AS stop_after, pr.unit_production_seconds,
         floor(x.work * p.speed / pr.unit_production_seconds)::int AS target,
         CASE WHEN p.live THEN least(49, greatest(0, floor(50 * (extract(epoch FROM :'now'::timestamptz - p.started) - CASE WHEN x.stops THEN p.stop_length ELSE 0 END) / x.work)))
              WHEN p.outcome < 0.03 THEN 20 WHEN p.outcome < 0.05 THEN 30 ELSE 50 END::int AS done,
         CASE WHEN p.live THEN 'InProgress' WHEN p.outcome < 0.03 THEN 'Cancelled' ELSE 'Completed' END AS status
  FROM picked p JOIN products pr ON pr.id = p.product_id
  -- Devam eden işte yalnızca çoktan bitmiş bir duruş olabilir.
  CROSS JOIN LATERAL (SELECT p.stops AND (NOT p.live OR p.started + (p.stop_place * p.total + p.stop_length) * interval '1 second' < :'now'::timestamptz) AS stops) y
  CROSS JOIN LATERAL (SELECT y.stops, p.total - CASE WHEN y.stops THEN p.stop_length ELSE 0 END AS work) x
  WHERE p.usage < 0.90
)
SELECT :last_order + row_number() OVER (ORDER BY starts_at, started) AS id, w.*, floor(target * scrap_rate)::int AS scrap,
       started + (work * done / 50 + CASE WHEN stopped THEN stop_length ELSE 0 END) * interval '1 second' AS finished
FROM worked w;
CREATE INDEX ON slots (starts_at);
ANALYZE slots;

INSERT INTO work_orders (id, machine_id, product_id, unit_production_seconds, priority, due_date, target_quantity, produced_quantity, scrap_quantity,
                         status, created_at, started_at, completed_at, cancelled_at, short_close_reason, assigned_to_id, created_by_id)
SELECT s.id, machine_id, product_id, unit_production_seconds, (ARRAY['Low','Normal','Normal','Normal','High','Urgent'])[1 + target % 6],
       day + CASE WHEN late < 0.06 THEN -1 ELSE floor(late * 7)::int END, target, target::bigint * done / 50, scrap::bigint * ((done + 5) / 10) / 5,
       status, starts_at - interval '3 days' + (started - starts_at) / 2, started, CASE WHEN status = 'Completed' THEN finished END,
       CASE WHEN status = 'Cancelled' THEN finished END, CASE WHEN status = 'Completed' AND done < 50 THEN 'Müşteri siparişi azalttı' END,
       o.id, (SELECT id FROM users WHERE user_name = 'planlama')
FROM slots s JOIN operators o ON o.n = s.operator ORDER BY s.id;
SELECT setval(pg_get_serial_sequence('work_orders', 'id'), (SELECT greatest(max(id), 1) FROM work_orders)) \g /dev/null

-- Her işe 50 giriş. Vardiya vardiya ve saat sırasıyla yazılır: gerçekte de makinelerin girişleri iç içe geçer.
DO $$ DECLARE w timestamptz; BEGIN
  FOR w IN SELECT DISTINCT starts_at FROM slots ORDER BY 1 LOOP
    INSERT INTO production_records (work_order_id, quantity, scrap_quantity, scrap_reason, recorded_by_id, operator_name, recorded_at, request_id, day, shift)
    SELECT id, quantity, scrap, CASE WHEN scrap > 0 THEN (ARRAY['Material','MachineFault','Setup','OperatorError','OutOfTolerance','Setup','Material','Other'])[1 + (id + k) % 8] END,
           user_id, full_name, at, uuidv7(at - clock_timestamp()), day, shift
    FROM (
      SELECT s.id, k, s.day, s.shift, o.id AS user_id, o.full_name, (s.target::bigint * k / 50 - s.target::bigint * (k - 1) / 50)::int AS quantity,
             CASE WHEN k % 10 = 5 THEN (s.scrap::bigint * ((k + 5) / 10) / 5 - s.scrap::bigint * ((k - 5) / 10) / 5)::int ELSE 0 END AS scrap,
             s.started + (s.work * k / 50 + CASE WHEN s.stopped AND s.work * k / 50 >= s.stop_after THEN s.stop_length ELSE 0 END) * interval '1 second' AS at
      FROM slots s JOIN operators o ON o.n = s.operator CROSS JOIN generate_series(1, s.done) k
      WHERE s.starts_at = w) r
    ORDER BY at;
  END LOOP;
END $$;

SELECT coalesce(max(id), 0) AS last_run FROM work_order_runs \gset
INSERT INTO work_order_runs (work_order_id, machine_id, started_at, ended_at, end_reason)
SELECT id, machine_id, started, CASE WHEN stopped THEN started + stop_after * interval '1 second' WHEN NOT live THEN finished END,
       CASE WHEN stopped THEN CASE WHEN stop_category = 'Breakdown' THEN 'Fault' ELSE 'MachineStopped' END
            WHEN live THEN NULL WHEN status = 'Cancelled' THEN 'Cancelled' WHEN done < 50 THEN 'ShortClosed' ELSE 'Completed' END
FROM slots ORDER BY id;
INSERT INTO work_order_runs (work_order_id, machine_id, started_at, ended_at, end_reason)
SELECT id, machine_id, started + (stop_after + stop_length) * interval '1 second', CASE WHEN NOT live THEN finished END,
       CASE WHEN live THEN NULL WHEN status = 'Cancelled' THEN 'Cancelled' WHEN done < 50 THEN 'ShortClosed' ELSE 'Completed' END
FROM slots WHERE stopped ORDER BY id;

-- Duruşlar ve aralarındaki çalışır dönemler.
SELECT coalesce(max(id), 0) AS last_change FROM machine_status_changes \gset
CREATE TEMP TABLE stops AS
SELECT machine_id, 'Maintenance' AS status, stop_category AS category, started + stop_after * interval '1 second' AS a,
       started + (stop_after + stop_length) * interval '1 second' AS b
FROM slots WHERE stopped
UNION ALL
SELECT m.id, 'Maintenance', 'PlannedMaintenance', w.starts_at + interval '30 minutes', w.starts_at + interval '30 minutes' + (2 + random() * 4) * interval '1 hour'
FROM machines m CROSS JOIN shift_windows((:'since'::timestamptz)::date - 1, (:'now'::timestamptz)::date) w
LEFT JOIN stopped s ON s.machine_id = m.id LEFT JOIN busy b ON b.machine_id = m.id
WHERE w.starts_at >= :'since' AND w.ends_at <= :'now' AND (s.at IS NULL OR w.ends_at <= s.at) AND (b.until IS NULL OR w.starts_at >= b.until)
  AND random() < 0.35 AND NOT EXISTS (SELECT 1 FROM slots x WHERE x.machine_id = m.id AND x.starts_at = w.starts_at)
\if :first
UNION ALL SELECT machine_id, status, category, at, NULL FROM stopped
\endif
;
\if :first
  INSERT INTO machine_status_changes (machine_id, status, started_at) SELECT id, 'Active', created_at FROM machines;
\endif
UPDATE machine_status_changes c SET ended_at = f.a FROM (SELECT machine_id, min(a) AS a FROM stops GROUP BY 1) f
WHERE c.machine_id = f.machine_id AND c.ended_at IS NULL;
INSERT INTO machine_status_changes (machine_id, status, category, reason, started_at, ended_at)
SELECT machine_id, status, category, reason, a, b
FROM (
  SELECT machine_id, status, category, CASE category WHEN 'Breakdown' THEN 'Arıza' WHEN 'PlannedMaintenance' THEN 'Periyodik bakım' WHEN 'OutOfUse' THEN 'Hurdaya ayrıldı' END AS reason, a, b FROM stops
  UNION ALL
  SELECT machine_id, 'Active', NULL, NULL, b, lead(a) OVER (PARTITION BY machine_id ORDER BY a) FROM stops) t
WHERE a IS NOT NULL ORDER BY a;

\if :first
  -- Sırada bekleyen işler: çalışan her makineye iki tane.
  INSERT INTO work_orders (machine_id, product_id, unit_production_seconds, priority, due_date, target_quantity, produced_quantity, scrap_quantity, status, created_at, assigned_to_id, created_by_id)
  SELECT m.id, p.id, p.unit_production_seconds, (ARRAY['Low','Normal','Normal','High','Urgent'])[1 + p.id % 5], (:'now'::timestamptz)::date - 1 + (m.id * 3 + k) % 14,
         ceil(24000 / p.unit_production_seconds)::int, 0, 0, 'Pending', :'now'::timestamptz - k * interval '3 hours', o.id, (SELECT id FROM users WHERE user_name = 'planlama')
  FROM machines m CROSS JOIN generate_series(1, 2) k JOIN products p ON p.id = 1 + (m.id * 97 + k * 31) % 10000 JOIN operators o ON o.n = 1 + (m.id - 1) / 4
  WHERE m.status = 'Active' ORDER BY k DESC, m.id;
  SELECT definition FROM saved_indexes \gexec
\endif

-- Günlük özetler: uygulamanın her kayıtta yaptığı işin toplu hâli. Gerçekte olduğu gibi gün sırasıyla yazılır;
-- karışık yazılsaydı raporlar her satırı diskte ayrı yerden okurdu.
INSERT INTO production_daily AS d (day, shift, machine_id, product_id, user_id, quantity, scrap_quantity, ideal_seconds)
SELECT r.day, r.shift, w.machine_id, w.product_id, r.recorded_by_id, sum(r.quantity), sum(r.scrap_quantity), sum((r.quantity::bigint + r.scrap_quantity) * w.unit_production_seconds)
FROM production_records r JOIN work_orders w ON w.id = r.work_order_id WHERE r.id > :last_record GROUP BY 1, 2, 3, 4, 5 ORDER BY 1, 2, 3, 4, 5
ON CONFLICT (day, shift, machine_id, product_id, user_id) DO UPDATE SET quantity = d.quantity + excluded.quantity,
  scrap_quantity = d.scrap_quantity + excluded.scrap_quantity, ideal_seconds = d.ideal_seconds + excluded.ideal_seconds;
INSERT INTO scrap_daily AS d (day, shift, machine_id, reason, quantity)
SELECT r.day, r.shift, w.machine_id, r.scrap_reason, sum(r.scrap_quantity)
FROM production_records r JOIN work_orders w ON w.id = r.work_order_id WHERE r.id > :last_record AND r.scrap_reason IS NOT NULL GROUP BY 1, 2, 3, 4 ORDER BY 1, 2, 3, 4
ON CONFLICT (day, shift, machine_id, reason) DO UPDATE SET quantity = d.quantity + excluded.quantity;
INSERT INTO machine_time_daily AS d (day, shift, machine_id, kind, seconds)
SELECT s.day, s.shift, t.machine_id, t.kind, sum(s.seconds)
FROM (
  SELECT machine_id, 'Run' AS kind, started_at, ended_at FROM work_order_runs WHERE id > :last_run AND ended_at IS NOT NULL
\if :first
\else
  UNION ALL SELECT r.machine_id, 'Run', r.started_at, r.ended_at FROM work_order_runs r JOIN finished f ON f.run_id = r.id
\endif
  UNION ALL SELECT machine_id, category, started_at, ended_at FROM machine_status_changes WHERE id > :last_change AND ended_at IS NOT NULL AND category IS NOT NULL) t
CROSS JOIN LATERAL shift_seconds(t.started_at, t.ended_at) s GROUP BY 1, 2, 3, 4 ORDER BY 1, 2, 3, 4
ON CONFLICT (day, shift, machine_id, kind) DO UPDATE SET seconds = d.seconds + excluded.seconds;

DELETE FROM demo_seed;
INSERT INTO demo_seed SELECT greatest(:'since'::timestamptz, (SELECT max(ends_at) FROM shift_windows((:'since'::timestamptz)::date - 1, (:'now'::timestamptz)::date + 1)
  WHERE starts_at < :'now'::timestamptz - interval '15 minutes'));
COMMIT;
\ir devices.sql
VACUUM (ANALYZE);

-- Üç ayrı yerdeki toplamlar aynı olmalıdır.
SELECT (SELECT count(*) FROM work_orders) AS "iş emri", r.n AS "üretim girişi", pg_size_pretty(pg_database_size(current_database())) AS boyut,
       CASE WHEN (r.good, r.scrap) = (w.good, w.scrap) AND (r.good, r.scrap) = (d.good, d.scrap) THEN 'tutuyor' ELSE 'TUTMUYOR' END AS toplamlar
FROM (SELECT count(*) AS n, sum(quantity) AS good, sum(scrap_quantity) AS scrap FROM production_records WHERE voided_at IS NULL) r,
     (SELECT sum(produced_quantity) AS good, sum(scrap_quantity) AS scrap FROM work_orders) w,
     (SELECT sum(quantity) AS good, sum(scrap_quantity) AS scrap FROM production_daily) d;
