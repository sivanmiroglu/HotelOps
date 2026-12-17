# HotelOps — Otel Yönetim ve Rezervasyon Sistemi

ASP.NET Core Web API + ASP.NET Core MVC + EF Core + SQL Server ile geliştirilmiş otel operasyon sistemi:
rezervasyon, oda müsaitliği, overbooking önleme, gecelik fiyatlandırma, check-in/check-out,
ödeme/fatura, housekeeping, bakım ve raporlama.

| | |
|---|---|
| **Backend** | ASP.NET Core Web API (.NET 10) |
| **Web arayüzü** | ASP.NET Core MVC (Razor + Bootstrap 5) |
| **ORM / DB** | Entity Framework Core 10 / SQL Server 2022 |
| **Kimlik** | ASP.NET Core Identity — API'de JWT, MVC'de Cookie |
| **Test** | xUnit v3, AwesomeAssertions, NSubstitute, Testcontainers |

---

## Hızlı başlangıç (macOS)

### Gereksinimler

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) → kontrol: `dotnet --version` (10.0.x olmalı)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- **Apple Silicon (M1/M2/M3/M4) Mac'lerde:** Docker Desktop → **Settings → General →
  "Use Rosetta for x86_64/amd64 emulation on Apple Silicon"** açık olmalı.
  SQL Server'ın ARM sürümü olmadığı için Intel sürümü Rosetta ile çalışır.

### Çalıştırma

```bash
# 1) SQL Server'ı başlat (ilk seferde imaj inmesi birkaç dakika sürebilir)
docker compose up -d

# 2a) MVC arayüzünü çalıştır  ->  http://localhost:5090
dotnet run --project src/HotelOps.Mvc

# 2b) (ayrı terminalde) Web API'yi çalıştır  ->  http://localhost:5080/swagger
dotnet run --project src/HotelOps.Api
```

İlk açılışta uygulama veritabanını **kendisi oluşturur**, tabloları kurar (migration) ve demo verileri ekler.
Elle SQL çalıştırmanız gerekmez.

### Demo kullanıcılar

Parola hepsi için: **`Password123!`**

| E-posta | Rol | Otel |
|---|---|---|
| `admin@hotelops.local` | Admin | Tümü |
| `manager@hotelops.local` | HotelManager | HotelOps Istanbul |
| `reception@hotelops.local` | Receptionist | HotelOps Istanbul |
| `housekeeping@hotelops.local` | HousekeepingStaff | HotelOps Istanbul |
| `maintenance@hotelops.local` | MaintenanceStaff | HotelOps Istanbul |
| `reception.antalya@hotelops.local` | Receptionist | HotelOps Antalya |

Örnek oda envanteri (Doküman 50.3–50.4): İstanbul'da 101–103 Standard, 201–202 Deluxe, 301 Suite; Antalya'da 101–102 Standard, 201 Family Room.

### API'yi Swagger'dan denemek

1. http://localhost:5080/swagger adresini açın.
2. `POST /api/v1/auth/login` → **Try it out** → e-posta/parola girip **Execute**.
3. Cevaptaki `accessToken` değerini kopyalayın.
4. Sağ üstteki **Authorize** butonuna yapıştırın. Artık diğer endpoint'ler bu kullanıcıyla çağrılır.

### Testleri çalıştırmak

```bash
dotnet test --project tests/HotelOps.UnitTests
dotnet test --project tests/HotelOps.IntegrationTests   # Docker açık olmalı
```

Integration testler kendi geçici SQL Server container'ını açıp kapatır, geliştirme veritabanınıza dokunmaz.

---

## Veritabanına bakmak (DBeaver / Azure Data Studio / Rider)

| Alan | Değer |
|---|---|
| Host | `localhost` |
| Port | `1433` |
| Kullanıcı | `sa` |
| Parola | `HotelOps_Dev_123!` |
| Veritabanı | `HotelOps` |
| Ek ayar | "Trust server certificate" = **true** |

> Bu şifre yalnızca yerel Docker container'ı içindir. Production'da bağlantı dizesi
> `ConnectionStrings__HotelOps` environment variable'ı ile verilir, repoda tutulmaz.

---

## Sorun giderme

| Belirti | Çözüm |
|---|---|
| `docker compose up` sonrası container sürekli yeniden başlıyor (M serisi Mac) | Docker Desktop'ta Rosetta ayarını açın (yukarıya bakın), Docker'ı yeniden başlatın, `docker compose up -d` |
| Uygulama açılırken `SQL Server is not ready yet... Retrying` yazıyor | Normal. SQL Server açılırken uygulama bekleyip tekrar dener. |
| `A network-related or instance-specific error` | Docker Desktop çalışıyor mu? `docker ps` çıktısında `hotelops-sqlserver` var mı? |
| `Address already in use` (port 5080/5090/1433) | O portu kullanan programı kapatın. Bilgisayarınızda ayrıca SQL Server kuruluysa 1433 çakışır. |
| `The current .NET SDK does not support targeting .NET 10.0` | `dotnet --version` 10.0.x değilse .NET 10 SDK kurun. |
| Veritabanını sıfırdan kurmak istiyorum | `docker compose down -v` sonra `docker compose up -d`. Uygulama tekrar açıldığında her şey yeniden oluşur. |

---

## Mimari

```
HotelOps.slnx
├── src/
│   ├── HotelOps.Domain           Entity'ler, enum'lar, domain kuralları (hiçbir şeye bağımlı değil)
│   ├── HotelOps.Application      DTO'lar, servis arayüzleri, use-case servisleri, validation, exception'lar
│   ├── HotelOps.Infrastructure   EF Core, AppDbContext, Identity, JWT, migration'lar, seed
│   ├── HotelOps.Api              REST controller'lar, JWT auth, Swagger, global exception handling
│   └── HotelOps.Mvc              Razor ekranları, cookie auth
└── tests/
    ├── HotelOps.UnitTests
    └── HotelOps.IntegrationTests
```

Bağımlılık yönü (Doküman Bölüm 12):

```
HotelOps.Api ──┐
               ├──► HotelOps.Application ──► HotelOps.Domain
HotelOps.Mvc ──┘            ▲
                            │
           HotelOps.Infrastructure
```

İş kuralları Application/Domain'dedir. Api ve Mvc aynı servisleri kullanır, controller'larda iş mantığı yoktur.

### Yeni migration eklemek

```bash
dotnet tool restore
dotnet ef migrations add <AnlamliIsim> --project src/HotelOps.Infrastructure --output-dir Persistence/Migrations
```

---

## Geliştirme planı

| Sprint | Kapsam | Durum |
|---|---|---|
| 1 | Foundation: solution, katmanlar, DbContext, Identity, JWT + Cookie auth, rol seed | ✅ |
| 2 | Hotel Inventory: otel, oda tipi, oda, oda durumu | ✅ |
| 3 | Guest: misafir CRUD, arama, profil | ✅ |
| 4 | Rate Management: fiyat planları, tarih bazlı fiyat | ✅ |
| 5 | Availability: müsaitlik algoritması ve API | ✅ |
| 6 | Reservation: oluşturma/güncelleme/iptal, overbooking önleme | ✅ |
| 7 | Front Desk: oda atama, check-in, check-out, Room Rack | ✅ |
| 8 | Finance: ödeme, fatura, bakiye | ✅ |
| 9 | Operations: housekeeping, bakım | ✅ |
| 10 | Quality: audit, logging, raporlar, testler | ✅ |

Her sprintin tasarım notları: [`docs/sprints`](docs/sprints).

## Demo senaryosu (hocaya sunum, ~10 dk)

Uygulama ilk açılışta İstanbul oteline **bugüne göre** demo verisi yükler: içeride bir misafir (Elif, 201), bugün gelecek iki misafir (John 102'ye atanmış; Anna'nın kimliği eksik), kirli oda 103 + temizlik görevi, arızalı oda 202, geçmiş ve iptal edilmiş rezervasyonlar.
(Demo verisi sadece veritabanında hiç rezervasyon yokken yüklenir. Sıfırdan başlamak için: `docker compose down -v && docker compose up -d`.)

1. **manager@** ile giriş → **Dashboard**: doluluk, kirli/satış dışı oda, bugünkü tahsilat, son 30 gün ADR/RevPAR.
2. **reception@** → **Ön Büro**: bugün gelecekler, room rack (renkler = oda durumu).
3. **Rezervasyonlar → + Yeni rezervasyon**: tarih seç → müsaitlik ve plan fiyatları (NRF'nin 1 gecede neden seçilemediğini göster) → misafir seç → oluştur. Detayda gecelik fiyat snapshot'ı.
4. **Anna'nın rezervasyonu** → oda ata → Check-in → *"Guest identity information is required"* hatası (iş kuralı). Misafiri düzenle, kimlik ekle, tekrar dene.
5. **John** → Check-in → Room rack'te 102 *Occupied*. Folio'ya minibar ekle.
6. Kartla öde, referans **FAIL** yaz → *declined* (sahte POS). Tekrar öde → bakiye 0 → **Check-out** → **fatura INV-…**. Oda 102 *Dirty*, temizlik görevi açıldı.
7. **housekeeping@** → **Temizlik**: Başla (oda *Cleaning*) → Tamamla (oda *Ready*).
8. **maintenance@** → **Bakım**: 202 kaydını Başla (*Maintenance*) → Çözüldü (*Ready*).
9. **manager@** → **Raporlar** (doluluk, ADR, RevPAR, iptal/no-show) ve **Audit Log** (yapılan her işlemin izi).
10. Swagger'da (`http://localhost:5080/swagger`) aynı akış API ile; **Antalya resepsiyonu** ile İstanbul rezervasyonuna erişim → 404 (otel izolasyonu).

> Overbooking koruması demo'su için integration testine bakın: `Concurrent_bookings_for_the_last_room_never_overbook` (aynı anda 6 istek → sadece 1 başarılı).
