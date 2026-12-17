# Sprint 1 — Foundation

## Bu sprintte ne yapıldı?

| Konu | Nerede? |
|---|---|
| 5 katmanlı solution + 2 test projesi | `HotelOps.slnx` |
| Ortak build ayarları, merkezi paket sürümleri | `Directory.Build.props`, `Directory.Packages.props` |
| Ortak entity tabanları, soft delete arayüzü, roller, enum'lar | `src/HotelOps.Domain` |
| Uygulama exception'ları, sayfalama, validation, `ICurrentUser` | `src/HotelOps.Application/Common` |
| `AppDbContext`, Identity, JWT üretimi, seed, migration | `src/HotelOps.Infrastructure` |
| JWT doğrulama, Swagger, global exception handler, `AuthController` | `src/HotelOps.Api` |
| Cookie login/logout, layout, Dashboard iskeleti | `src/HotelOps.Mvc` |
| SQL Server container'ı | `docker-compose.yml` |
| Unit (14) + Integration (6) test, GitHub Actions CI | `tests/`, `.github/workflows/ci.yml` |

---

## Önemli kararlar ve nedenleri

### 1. Katmanlar ve bağımlılık yönü
Domain hiçbir şeye bağımlı değil. Application sadece Domain'i bilir. Infrastructure, Application'daki
arayüzleri (`IApplicationDbContext`, `IAuthService`) **implemente eder**. Api ve Mvc sadece "kim ne
implemente ediyor" bilgisini DI'a verir (`AddApplication()`, `AddInfrastructure()`).

**Neden?** İş kuralları (Application) veritabanı teknolojisinden bağımsız olur ve unit test yazılabilir.
Api ve Mvc aynı servisi kullandığı için bir kuralı iki yerde yazmayız.

### 2. Repository pattern yok, `IApplicationDbContext` var
EF Core'un `DbSet<T>`'si zaten bir repository, `DbContext` zaten bir Unit of Work. Üstüne
`IRepository<T>` yazmak çoğu zaman sadece kod tekrarı olur ve `Include`, projection, `AsNoTracking`
gibi EF özelliklerini gizler. Bunun yerine Application, `IApplicationDbContext` arayüzünü kullanır.

**Bedeli:** Application projesi `Microsoft.EntityFrameworkCore` paketine referans verir (SQL Server'a değil).
Bu, Clean Architecture topluluğunda yaygın ve bilinçli bir uzlaşıdır.

### 3. `ApplicationUser` neden Domain'de değil de Infrastructure'da?
`IdentityUser` bir ASP.NET sınıfıdır. Domain'i framework bağımlılığından temiz tutmak için kullanıcı
sınıfını Infrastructure'a koyduk. Domain'deki entity'ler kullanıcıya sadece `string UserId` ile referans verir.

### 4. API'de JWT, MVC'de Cookie — aynı kullanıcı tablosu
- **API** (mobil, Postman, başka servisler) → durumsuz (stateless) olmalı → **JWT Bearer**.
- **MVC** (tarayıcı) → cookie tarayıcıda otomatik gönderilir, `HttpOnly` ile JavaScript okuyamaz → **Cookie**.

İkisi de aynı Identity tablolarını kullanır. Token/cookie içinde aynı bilgiler var: `sub`, `email`,
`role`, `hotelId`. `ICurrentUser` ikisini de okuyabilir, servisler farkı bilmez.

### 5. "Varsayılan olarak kilitli" yetkilendirme (Fallback Policy)
`SetFallbackPolicy(RequireAuthenticatedUser)` → `[Authorize]` yazmayı unutsak bile endpoint giriş ister.
Açık olması gereken yerler (login, health) bilinçli olarak `[AllowAnonymous]` ile işaretlenir.

### 6. Global exception handling + ProblemDetails
Servisler hata durumunda anlamlı exception fırlatır (`NotFoundException`, `RoomNotAvailableException`...).
`GlobalExceptionHandler` bunları HTTP koduna çevirir:

| Exception | HTTP |
|---|---|
| `ValidationException`, `BusinessRuleException` | 400 |
| `UnauthorizedException` | 401 |
| `ForbiddenException` | 403 |
| `NotFoundException` | 404 |
| `ConflictException`, `RoomNotAvailableException`, `ReservationStateException`, `ConcurrencyException`, `DbUpdateConcurrencyException` | 409 |
| Diğer her şey | 500 (detay gizlenir, sadece loglanır) |

Controller'larda `try/catch` yok.

### 7. Otomatik audit alanları ve soft delete
`AuditableEntityInterceptor`, `SaveChanges` öncesi `CreatedAt/CreatedByUserId/UpdatedAt` alanlarını doldurur.
`ISoftDeletable` entity'ler silinmek istenirse `IsDeleted = true` yapılır. Global query filter sayesinde
silinmişler sorgulara gelmez.

### 8. Zaman: `TimeProvider`
`DateTime.UtcNow` yerine .NET'in `TimeProvider` sınıfını kullanıyoruz. Testlerde `FakeTimeProvider` ile
"bugün 10 Ekim 2026" diyebiliyoruz. Rezervasyon ve check-in testlerinde çok işe yarayacak.

### 9. Diğer küçük ama önemli detaylar
- Tüm `decimal` alanlar varsayılan olarak `decimal(18,2)`, vergi oranı `decimal(5,4)`.
- Enum'lar veritabanında metin olarak saklanır (`"Confirmed"`, `"Dirty"`). SQL'de okunması kolay olur.
- Login'de "e-posta yok" ile "parola yanlış" aynı mesajı verir. Böylece hangi e-postaların kayıtlı olduğu dışarı sızmaz.
- 5 hatalı denemede hesap 5 dakika kilitlenir (brute-force koruması).
- Parola ve token hiçbir zaman loglanmaz.
- `Microsoft.Bcl.Cryptography` dolaylı paketinde bilinen bir güvenlik açığı vardı. Central Package Management
  ile yamalı sürüme sabitlendi.
- Integration testler in-memory DB değil, Testcontainers ile **gerçek SQL Server** kullanır.

---

## Hocanın sorabileceği sorular

**S: Neden Repository pattern kullanmadın?**
C: Bkz. karar 2. DbContext zaten Unit of Work + Repository. Ekstra soyutlama gereksiz kod üretir.
Test edilebilirlik için `IApplicationDbContext` arayüzü yeterli.

**S: JWT ile Cookie arasındaki fark nedir, neden ikisi birden?**
C: Bkz. karar 4.

**S: Token'ın süresi dolarsa ne olur?**
C: `ValidateLifetime = true`. Süresi dolan token 401 alır, kullanıcı tekrar login olur.
Süre `Jwt:AccessTokenMinutes` ayarından gelir (varsayılan 60 dk). Refresh token bonus kapsamında.

**S: JWT signing key neden appsettings.Development.json'da?**
C: Sadece geliştirme anahtarı. `appsettings.json`'da boş. Production'da `Jwt__SigningKey`
environment variable'ı ile verilir. Anahtar yoksa ya da 32 karakterden kısaysa uygulama hiç açılmaz (fail fast).

**S: İki uygulama (Api ve Mvc) aynı anda migration çalıştırırsa ne olur?**
C: EF Core 9+ migration sırasında veritabanında kilit alır (`Acquiring an exclusive lock` logu).
İkinci uygulama birincinin bitirmesini bekler.

**S: Integration testte neden InMemory provider kullanmadın?**
C: InMemory provider transaction, unique index, RowVersion ve SQL'e özgü davranışları desteklemiyor.
Overbooking ve concurrency testleri (Sprint 6-7) ancak gerçek SQL Server'da anlamlı.
