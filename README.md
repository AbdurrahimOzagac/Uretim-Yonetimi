# Üretim İş Emri Yönetim Sistemi

İş emirlerini, makineleri ve üretimi takip eder; kim ne yaptıysa kaydeder, fire, duruş ve OEE raporu verir.

ASP.NET Core (.NET 10) · PostgreSQL 18 · React + TypeScript (Vite) · Docker Compose

## Çalıştırma

Yalnızca Docker gerekir.

```powershell
Copy-Item .env.example .env   # yalnızca ilk kurulumda, .env yoksa
docker compose up -d --build
```

Başlatmadan önce `.env` içindeki iki şifreyi değiştirin. http://localhost:8080 adresinde `admin` kullanıcı adı ve `ADMIN_PASSWORD` şifresiyle girilir. Bu ilk hesap bütün rollere sahiptir; diğer kullanıcılar Kullanıcılar sayfasından eklenir ve ilk girişte şifrelerini değiştirir.

```powershell
docker compose ps        # servislerin durumu
docker compose logs api  # backend logları
docker compose down      # durdurur, veriler kalır
docker compose down -v   # durdurur ve VERİLERİ SİLER
```

Güncelleme de `docker compose up -d --build` ile yapılır; tablolar açılışta kendiliğinden yenilenir. Önce yedek alın.

## Roller

| Yetki | Operatör | Vardiya amiri | Planlama | Bakım | Yönetim | Sistem yöneticisi |
|---|:-:|:-:|:-:|:-:|:-:|:-:|
| Kayıtları görme | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| Başlatma, duraklatma, üretim girme, arıza bildirme | ✓ | ✓ | | | | |
| Üretim girişini geri alma | kendisininki, 12 saat | ✓ | | | | |
| Eksik kapatma | | ✓ | | | | |
| Operatör atama | | ✓ | ✓ | | | |
| İş emri açma, düzenleme, iptal; ürünler ve kategorileri | | | ✓ | | | |
| Makineyi durdurma ve açma | | ✓ | | ✓ | | |
| Makine ve makine tipi ekleme, düzenleme | | | | ✓ | | |
| Dashboard ve raporlar | | ✓ | ✓ | ✓ | ✓ | |
| Operatör karşılaştırma | | ✓ | | | ✓ | |
| İşlem geçmişi | | | | | ✓ | ✓ |
| Kullanıcı yönetimi | | | | | | ✓ |

Bir kişiye birden çok rol verilebilir. Tablo tek yerde durur: `backend/WorkOrders.Api/Common/Permissions.cs`. Kontrolü sunucu yapar; arayüz yalnızca kullanılamayacak düğmeleri gizler.

## İş kuralları

**İş emri**
- Bekliyor → Devam ediyor → Tamamlandı. Duraklatılan iş, miktarını koruyarak bekleyenlere döner ve sürdürülebilir. İptal, girilmiş üretimi silmez.
- İş yalnızca aktif ve boştaki makinede başlar. Makine durdurulursa üzerindeki iş duraklar. Arıza bildirimi ikisini birden yapar.
- Hedefe ulaşan iş kendiliğinden tamamlanır, hedefi aşan giriş reddedilir. Hedefe ulaşmayacak iş, nedeni yazılarak eksik kapatılır.
- Fire hedefe sayılmaz ve nedeni zorunludur.
- Geri alınan üretim silinmez, toplamlardan düşülür. Tamamlanan işin sağlam üretimi geri alınırsa iş yeniden açılır.
- Atama yol gösterir; başka bir operatör de işi başlatabilir.
- Pasif ürüne iş emri açılamaz. Ürünün birim süresi değişirse eski iş emirleri kendi süresini korur.

**Vardiya**
- Varsayılan: 08–16, 16–24, 00–08 ve pazartesi–cumartesi. Değiştirmek için `docker-compose.yml` içinde `api` servisinin `environment` bölümüne örneğin şunlar eklenir:

  ```yaml
  Factory__Shifts__0__Name: Gündüz
  Factory__Shifts__0__Start: "08:00"
  Factory__Shifts__0__End: "18:00"
  Factory__WorkingDays__0: "1"   # 1 pazartesi, 7 pazar; diğer günler __1, __2…
  ```

  Verilen liste varsayılanın tamamının yerine geçer. Hatalı veya çakışan ayarda uygulama açılmaz ve nedenini loga yazar.
- Gece yarısını aşan vardiya başladığı günün sayılır. Vardiya dışındaki üretim ayrıca gösterilir. Ayar değişikliği eski kayıtların vardiyasını değiştirmez.

**OEE** = kullanılabilirlik × performans × kalite
- Kullanılabilirlik = çalışma / (çalışma + duruş). Performans = standart süre / çalışma (en fazla %100). Kalite = sağlam / toplam.
- Yalnızca vardiya saatleri sayılır. Planlı bakım ve kullanım dışı süre hesaba girmez; işi olmayan makinenin boş süresi ayrıca gösterilir.
- Operatörler adetle değil, ürettikleri işin standart süresiyle karşılaştırılır.

## Teknik kararlar

- **Eşzamanlılık:** değişiklikler satır kilidiyle sıraya girer. Makine başına tek devam eden iş, hedefin aşılmaması ve durum/tarih tutarlılığı veritabanı kısıtlarıyla da korunur.
- **Çift kayıt:** bağlantı koparsa aynı giriş aynı `requestId` ile tekrar gönderilir ve bir kez sayılır.
- **Raporlar** ham kayıtları değil, günlük özet tablolarını okur. Özetler üretim girişiyle aynı transaction içinde güncellenir; `SELECT rebuild_summaries();` onları ham kayıtlardan yeniden kurar.
- **Excel ve PDF** ekrandaki raporun verisinden tarayıcıda hazırlanır; aynı filtreler ve aynı yetkiler geçerlidir. Excel dosyasında bütün makineler bulunur. PDF için tarayıcının “PDF olarak kaydet” seçeneği kullanılır.
- **Listeler** en çok 10.000 kayıt sayar ve gezdirir; daha fazlası "10.000+" görünür. Daha eskisine arama ve filtreyle ulaşılır.
- **İşlem geçmişi** değişiklikle aynı transaction içinde yazılır. Üretim girişlerinin kimin olduğu kendi kayıtlarında durur.
- **Oturum**, JavaScript'in okuyamadığı bir çerezdedir. 5 yanlış şifre hesabı 5 dakika kilitler. Rol değişikliği veya hesabın kapatılması açık oturumlara en geç 1 dakikada yansır.

## API

Tanım: `/api/openapi/v1.json` (giriş gerekir). Sağlık: `/api/health/ready`.

| Adres | İşlev |
|---|---|
| `/api/auth/login`, `logout`, `me`, `password`, `activity` | Oturum, yetkiler, şifre ve kendi işlemleri |
| `/api/work-orders` | Liste, açma, düzenleme; `/{id}/start`, `pause`, `report-fault`, `short-close`, `cancel`, `assignment`, `runs` |
| `/api/work-orders/{id}/production-records` | Üretim kayıtları ve girişi; `/{recordId}/void` geri alır |
| `/api/machines` | Liste, ekleme, düzenleme; `/{id}/status`, `status-changes`, `status-summary` |
| `/api/products` | Liste, ekleme, düzenleme; `/categories` |
| `/api/dashboard`, `/api/dashboard/machines` | Anlık sayılar ve canlı makine panosu |
| `/api/reports`, `/operators`, `/shifts` | Üretim, fire, duruş ve OEE; operatörler. `from`, `to` (en fazla 366 gün), `shift`, `machineId` |
| `/api/users`, `/api/audit` | Kullanıcılar ve işlem geçmişi |

Listelerde `search`, `page`, `pageSize`, `sort`, `desc` ve filtreler kullanılır. Hatalar `ProblemDetails` biçimindedir: 400 geçersiz veri, 401 giriş yok, 403 yetki yok, 404 kayıt yok, 409 kural çakışması.

## Performans

102 milyon üretim girişi, 2,1 milyon iş emri ve 500 makineyle ölçüldü (5 yıllık veri, 22 GB; i7-10700, Docker Desktop, tek kullanıcı, 7 isteğin ortancası):

| İstek | Süre |
|---|---|
| İş emri listesi ve filtreler | 5–28 ms |
| İş emri detayı ve üretim kayıtları | 14–22 ms |
| Arama | 17–394 ms |
| Tüm işleri önceliğe, termine veya ilerlemeye göre sıralama | 296–306 ms |
| Dashboard sayıları | 125 ms |
| Canlı makine panosu | 8 ms |
| Rapor: bugün / 30 gün / 1 yıl | 10 / 32 / 438 ms |
| Operatör karşılaştırma: 30 gün / 1 yıl | 25 / 255 ms |

Rapor süreleri ham kayıt sayısına değil, seçilen döneme bağlıdır. Arama, sıralama ve dashboard sayıları ise iş emri sayısıyla birlikte uzar; on milyonlarca iş emrinde ilk ele alınacak yerler bunlardır.

## Büyük veri ve sunum ortamı

Asıl uygulamadan ayrı bir veritabanıyla http://localhost:8081 adresinde çalışır.

```powershell
docker compose -f docker-compose.demo.yml up -d --build
```

Veriyi üretir. İlk seferde 5 yıl (100 milyon giriş, yaklaşık 20 dakika ve 22 GB disk), sonraki seferlerde yalnızca bugüne kadar eksik kalan vardiyalar:

```powershell
docker compose -f docker-compose.demo.yml exec -T db psql -U app -d work_orders -q -f /demo/seed.sql
```

Hesaplar `operator`, `amir`, `planlama`, `bakim`, `yonetim` ve `sistem`; şifreleri `.env` içindeki `ADMIN_PASSWORD`. Süreler `bash tools/demo/measure.sh` ile ölçülür.

Kısa sunum akışı:
1. Sunumdan önce ikinci komutla veriyi bugüne tamamlayın.
2. `yonetim`: dashboard, canlı makine panosu, OEE ve duruş raporu; raporu Excel veya PDF olarak alma.
3. `operator`: bir işe üretim girin, sonra arıza bildirin. İş duraklar, makine bakıma geçer.
4. `bakim`: makineyi yeniden açın.
5. `yonetim`: İşlem Geçmişi'nde az önce kimin ne yaptığını gösterin.

## Gerçek kullanıma geçiş

- **Diğer bilgisayarlardan erişim:** uygulama güvenlik için yalnızca kurulu olduğu bilgisayardan açılır. Ağa açmak için `docker-compose.yml` içinde `web` servisinin `127.0.0.1:8080:80` satırı `8080:80` yapılır.
- **HTTPS:** şifreler ağda açık gitmesin diye önüne sertifikalı bir ters proxy konmalı ve `api` servisine `Auth__SecureCookie: "true"` eklenmelidir.
- **Yedek:**

  ```powershell
  docker compose exec -T db pg_dump -U app -Fc -f /tmp/yedek.dump work_orders
  docker compose cp db:/tmp/yedek.dump backups/yedek.dump
  ```

  Geri yükleme, şu anki verinin yerine yedeği koyar:

  ```powershell
  docker compose stop api
  docker compose cp backups/yedek.dump db:/tmp/yedek.dump
  docker compose exec -T db pg_restore -U app -d work_orders --clean --if-exists /tmp/yedek.dump
  docker compose start api
  ```

  Yedekler başka bir bilgisayara da kopyalanmalıdır.

## Testler

.NET 10 SDK ve çalışan Docker gerekir; testler geçici bir PostgreSQL açar.

```powershell
dotnet test backend/WorkOrders.Tests
```
