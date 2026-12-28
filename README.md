# Üretim İş Emri Yönetim Sistemi

ASP.NET Core (.NET 10) · PostgreSQL 18 · React + TypeScript (Vite) · Docker Compose

## Çalıştırma

Yalnızca Docker gerekir.

```powershell
Copy-Item .env.example .env   # yalnızca ilk kurulumda, .env yoksa
docker compose up -d --build
```

| Adres | İçerik |
|---|---|
| http://localhost:8080 | Uygulama |
| http://localhost:8080/api/health/ready | API ve veritabanı durumu |
| http://localhost:8080/api/openapi/v1.json | API tanımı |

```powershell
docker compose ps        # servislerin durumu
docker compose logs api  # backend logları
docker compose down      # durdurur, veriler kalır
docker compose down -v   # durdurur ve VERİLERİ SİLER
```

## Yapı

- `backend/`: REST API
- `frontend/`: React arayüzü; Nginx sunar ve `/api` isteklerini backend'e iletir
- `docker-compose.yml`: `db`, `api` ve `web` servisleri

## Veritabanı

`machines` ve `products` → `work_orders` → `production_records`

Kritik kurallar veritabanında da korunur: makine başına en fazla bir devam eden iş emri (kısmi unique index), hedefin aşılamaması ve durum/tarih tutarlılığı (CHECK). Tablolar API açılırken migration'larla otomatik oluşur.

## API

| İstek | İşlev |
|---|---|
| `GET /api/machines?search=&status=&page=&pageSize=` | Makineleri listeler |
| `GET /api/machines/{id}` | Tek makine |
| `POST /api/machines` | Makine ekler |
| `PUT /api/machines/{id}/status` | Durum günceller (`Active`, `Passive`, `Maintenance`) |
| `GET /api/products?search=&page=&pageSize=` | Ürünleri listeler |
| `GET /api/products/{id}` | Tek ürün |
| `POST /api/products` | Ürün ekler |
| `PUT /api/products/{id}` | Ürün günceller |
| `GET /api/work-orders?search=&status=&machineId=&productId=&page=&pageSize=` | İş emirlerini listeler |
| `GET /api/work-orders/{id}` | İş emri detayı |
| `POST /api/work-orders` | İş emri oluşturur |
| `POST /api/work-orders/{id}/start` | Başlatır |
| `POST /api/work-orders/{id}/cancel` | İptal eder |
| `GET /api/work-orders/{id}/production-records` | Üretim kayıtları |
| `POST /api/work-orders/{id}/production-records` | Üretim girer; isteğe bağlı `requestId` çift kaydı önler |
| `GET /api/dashboard` | Özet sayılar ve en çok üreten 10 makine |

Listelerde `sort` (sütun adı) ve `desc` (`true`/`false`) ile sıralama yapılır.

Hatalar `ProblemDetails` biçiminde döner: 400 geçersiz veri, 404 kayıt yok, 409 kural çakışması.

## Testler

.NET 10 SDK ve çalışan Docker gerekir; testler geçici bir PostgreSQL açar.

```powershell
dotnet test backend/WorkOrders.Tests
```

## İş kuralları

- Bekliyor → Devam ediyor → Tamamlandı. İlk iki durumdan iptal edilebilir; iptal, girilmiş üretimi silmez.
- İş emri yalnızca aktif ve boştaki makinede başlar. Devam eden işi olan makine pasife veya bakıma alınamaz.
- Hedefi aşan üretim girişi tümüyle reddedilir. Hedefe ulaşan iş otomatik tamamlanır, elle tamamlanamaz.
- Dashboard miktarlarına iptal edilen iş emirleri dahil değildir.

Eşzamanlı istekler satır kilidiyle sıraya girer; veritabanı kısıtları ikinci güvenlik katmanıdır.

## Performans

1 milyon iş emri ve 3,9 milyon üretim kaydıyla ölçüldü (i7-10700, Docker Desktop, tek kullanıcı, 7 isteğin ortancası):

| İstek | Süre |
|---|---|
| İş emri listesi, ilk sayfa | 24 ms |
| Liste, 50.000. (son) sayfa | 156 ms |
| Duruma göre filtre (930 bin sonuç) | 34 ms |
| Arama | 43–151 ms |
| İş emri detayı | 14 ms |
| Dashboard | 68 ms |

20 eşzamanlı istekte p95: liste 35 ms, arama 138 ms, dashboard 169 ms.

İş emri listesini farklı sütunlara göre sıralamak 25–190 ms sürer.

Bu ölçekte cache veya özet tablo gerekmedi. Arama, son sayfalar ve dashboard süresi veriyle birlikte büyür; on milyonlarca iş emrinde ilk ele alınacak yerler bunlardır.

Ölçümü tekrarlamak için boş ve geçici bir veritabanında `tools/load-test/seed.sql`, ardından `tools/load-test/measure.sh` çalıştırılır.
