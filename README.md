# Üretim İş Emri Yönetim Sistemi

ASP.NET Core (.NET 10) · PostgreSQL 18 · React + TypeScript (Vite) · Docker Compose

> Geliştirme aşamasında: iskelet ve veritabanı şeması hazır.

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
