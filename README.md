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

`machines` ve `products` → `work_orders` → `production_records`; `machines` → `machine_status_changes`

Kritik kurallar veritabanında da korunur: makine başına en fazla bir devam eden iş emri (kısmi unique index), hedefin aşılamaması ve durum/tarih tutarlılığı (CHECK). Tablolar API açılırken migration'larla otomatik oluşur.

## API

| İstek | İşlev |
|---|---|
| `GET /api/machines?search=&status=&type=&maintenanceDue=&page=&pageSize=` | Makineleri listeler |
| `GET /api/machines/{id}` | Tek makine |
| `POST /api/machines` | Makine ekler |
| `PUT /api/machines/{id}` | Makine bilgilerini günceller |
| `PUT /api/machines/{id}/status` | Durum günceller (`Active`, `Passive`, `Maintenance`); durdururken `reason` zorunlu |
| `GET /api/machines/{id}/status-changes` | Durum geçmişi |
| `GET /api/machines/{id}/status-summary` | Son 30 günde her durumda geçen süre |
| `GET /api/products?search=&category=&isActive=&page=&pageSize=` | Ürünleri listeler |
| `GET /api/products/categories` | Kullanılan kategoriler |
| `GET /api/products/{id}` | Tek ürün |
| `POST /api/products` | Ürün ekler |
| `PUT /api/products/{id}` | Ürün günceller |
| `GET /api/work-orders?search=&status=&priority=&overdue=&machineId=&productId=&page=&pageSize=` | İş emirlerini listeler |
| `GET /api/work-orders/{id}` | İş emri detayı |
| `POST /api/work-orders` | İş emri oluşturur |
| `PUT /api/work-orders/{id}` | Öncelik, termin ve notu günceller |
| `POST /api/work-orders/{id}/start` | Başlatır |
| `POST /api/work-orders/{id}/cancel` | İptal eder |
| `GET /api/work-orders/{id}/production-records` | Üretim kayıtları |
| `POST /api/work-orders/{id}/production-records` | Sağlam üretim ve fire girer; isteğe bağlı `requestId` çift kaydı önler |
| `POST /api/work-orders/{id}/production-records/{recordId}/void` | Yanlış girişi geri alır |
| `GET /api/dashboard` | Özet sayılar, uyarılar ve en çok üreten 10 makine |
| `GET /api/dashboard/production?from=&to=` | Günlük üretim, fire ve fire nedenleri (en fazla 366 gün) |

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
- Fire hedefe sayılmaz: hedef 100 ise iş, 100 sağlam ürün çıkınca biter. Fire girilirken neden zorunludur.
- Yanlış üretim girişi, iş devam ederken geri alınabilir. Kayıt silinmez, toplamlardan düşülür.
- Termini geçmiş bekleyen veya devam eden iş "gecikti" sayılır. Öncelik, termin ve not iş kapanana kadar değişebilir.
- Makine durdurulurken neden yazılır; her durum değişikliği geçmişte kalır. Bakımına 7 gün kalan veya bakımı geçen makine uyarı verir.
- Pasif ürüne yeni iş emri açılamaz. Ürünün birim süresi değişirse eski iş emirleri kendi süresini korur.
- Gün sınırları fabrikanın saatine göredir (`Factory:TimeZone`, varsayılan `Europe/Istanbul`).
- Dashboard miktarlarına iptal edilen iş emirleri dahil değildir. Günlük üretim grafiği ise sahada yapılan bütün üretimi gösterir.

Eşzamanlı istekler satır kilidiyle sıraya girer; veritabanı kısıtları ikinci güvenlik katmanıdır.

## Performans

1 milyon iş emri ve 3,9 milyon üretim kaydıyla ölçüldü (i7-10700, Docker Desktop, tek kullanıcı, 7 isteğin ortancası):

| İstek | Süre |
|---|---|
| İş emri listesi, ilk sayfa | 45 ms |
| Liste, 50.000. (son) sayfa | 176 ms |
| Duruma göre filtre (930 bin sonuç) | 37 ms |
| Geciken işler (20 bin sonuç) | 30 ms |
| Arama | 60–153 ms |
| İş emri detayı | 15 ms |
| Dashboard | 79 ms |
| Üretim raporu, 30 gün (336 bin kayıt) | 177 ms |
| Üretim raporu, 1 yıl (3,9 milyon kayıt) | 1,6 sn |

20 eşzamanlı istekte p95: liste 45 ms, arama 180 ms, dashboard 225 ms (ilk ölçümde 457 ms), 30 günlük rapor 325 ms.

İş emri listesini farklı sütunlara göre sıralamak 25–190 ms sürer.

Bu ölçekte cache veya özet tablo gerekmedi. Arama, son sayfalar, dashboard ve uzun dönem raporların süresi veriyle birlikte büyür; on milyonlarca iş emrinde ilk ele alınacak yerler bunlardır.

Ölçümü tekrarlamak için boş ve geçici bir veritabanında `tools/load-test/seed.sql`, ardından `tools/load-test/measure.sh` çalıştırılır.
