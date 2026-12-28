-- Performans ölçümü için büyük veri üretir: 500 makine, 10.000 ürün,
-- 1 milyon iş emri, yaklaşık 3,9 milyon üretim kaydı.
-- YALNIZCA boş ve geçici bir veritabanında çalıştırın.
\set ON_ERROR_STOP on
DO $$ BEGIN
  IF EXISTS (SELECT 1 FROM machines) OR EXISTS (SELECT 1 FROM products) THEN
    RAISE EXCEPTION 'Veritabanı boş değil, veri üretilmedi.';
  END IF;
END $$;

BEGIN;
SELECT setseed(0.42);                       -- her çalıştırmada aynı veri
SET LOCAL session_replication_role = replica; -- hız için FK kontrolünü atlar; veri zaten tutarlı üretilir

INSERT INTO machines (code, name, type, location, next_maintenance_date, status)
SELECT 'MK-' || lpad(i::text, 4, '0'),
       (ARRAY['Pres','Torna','Freze','Kaynak','Işık Kesim'])[1 + i % 5] || ' ' || i,
       (ARRAY['Press','Lathe','Milling','Welding','Cnc'])[1 + i % 5],
       'Hat ' || 1 + i % 12,
       current_date + i % 180,
       CASE WHEN i <= 450 THEN 'Active' WHEN i <= 480 THEN 'Maintenance' ELSE 'Passive' END
FROM generate_series(1, 500) i;

-- Her makinenin 200 duruş kaydı: haftada birkaç kez bakım, sonra yeniden aktif.
INSERT INTO machine_status_changes (machine_id, status, reason, started_at, ended_at)
SELECT m.id,
       CASE WHEN n = 200 THEN m.status WHEN n % 2 = 0 THEN 'Active' ELSE 'Maintenance' END,
       CASE WHEN n % 2 = 1 THEN 'Periyodik bakım' END,
       now() - (201 - n) * interval '43 hours',
       CASE WHEN n < 200 THEN now() - (200 - n) * interval '43 hours' END
FROM machines m CROSS JOIN generate_series(1, 200) n
ORDER BY m.id, n;

INSERT INTO products (stock_code, name, category, unit_production_seconds)
SELECT 'STK-' || lpad(i::text, 6, '0'),
       (ARRAY['Vida','Somun','Mil','Dişli','Flanş','Yatak','Kapak','Conta'])[1 + i % 8] || ' ' || i,
       (ARRAY['Bağlantı','Aktarma','Sızdırmazlık'])[1 + i % 3],
       round((1 + random() * 299)::numeric, 2)
FROM generate_series(1, 10000) i;

-- Son 400 iş devam ediyor (makine başına bir tane), %2 bekliyor, %5 iptal, kalanı tamamlandı.
-- power(random(), 2): bazı makine ve ürünler diğerlerinden çok daha yoğun olur.
INSERT INTO work_orders (machine_id, product_id, unit_production_seconds, priority, due_date,
                         target_quantity, produced_quantity, scrap_quantity, status, created_at, started_at, completed_at, cancelled_at)
SELECT machine_id, product_id, p.unit_production_seconds,
       (ARRAY['Low','Normal','Normal','Normal','High','Urgent'])[1 + target % 6], created::date + 7,
       target, produced, produced / 40,
       status, created,
       CASE WHEN status <> 'Pending' THEN created + interval '1 hour' END,
       CASE WHEN status = 'Completed' THEN created + interval '9 hours' END,
       CASE WHEN status = 'Cancelled' THEN created + interval '5 hours' END
FROM (
  SELECT *, CASE status WHEN 'Completed' THEN target WHEN 'InProgress' THEN target / 2 WHEN 'Cancelled' THEN target / 3 ELSE 0 END AS produced
  FROM (
    SELECT i, CASE WHEN i > 999600 THEN i - 999600 ELSE 1 + floor(500 * power(random(), 2))::int END AS machine_id,
           1 + floor(10000 * power(random(), 2))::int AS product_id,
           50 + floor(random() * 1000)::int AS target,
           CASE WHEN i > 999600 THEN 'InProgress' WHEN r < 0.02 THEN 'Pending' WHEN r < 0.07 THEN 'Cancelled' ELSE 'Completed' END AS status,
           now() - (1000000 - i) * interval '30 seconds' - interval '10 hours' AS created
    FROM (SELECT i, random() AS r FROM generate_series(1, 1000000) i) s
  ) t
) o JOIN products p ON p.id = o.product_id
ORDER BY o.i;

-- Her işin üretimi dört girişe bölünür; firesi son girişte bildirilir.
INSERT INTO production_records (work_order_id, quantity, scrap_quantity, scrap_reason, operator_name, recorded_at)
SELECT w.id,
       CASE WHEN n < 4 THEN w.produced_quantity / 4 ELSE w.produced_quantity - 3 * (w.produced_quantity / 4) END,
       CASE WHEN n = 4 THEN w.scrap_quantity ELSE 0 END,
       CASE WHEN n = 4 AND w.scrap_quantity > 0
            THEN (ARRAY['Material','MachineFault','Setup','OperatorError','OutOfTolerance','Other'])[1 + w.id % 6] END,
       'Operatör ' || w.machine_id % 40,
       w.started_at + n * interval '1 hour'
FROM work_orders w CROSS JOIN generate_series(1, 4) n
WHERE w.produced_quantity > 0;
COMMIT;

VACUUM ANALYZE;
