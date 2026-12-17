# Sprint 2 — Hotel Inventory

## Bu sprintte ne yapıldı?

| Konu | Nerede? |
|---|---|
| `RoomType`, `Room` entity'leri, oda durum makinesi | `src/HotelOps.Domain/Entities`, `Domain/Rules/RoomStatusTransitions.cs` |
| Kaynak bazlı yetkilendirme yardımcıları (`VisibleTo`, `ResolveHotelFilter`) | `Application/Common/Security/CurrentUserExtensions.cs` |
| `HotelService`, `RoomTypeService`, `RoomService` + DTO + validator | `Application/Features/{Hotels,RoomTypes,Rooms}` |
| Kim hangi durumu elle verebilir? | `Application/Features/Rooms/RoomStatusPolicy.cs` |
| EF yapılandırmaları, unique index'ler, check constraint'ler, `rowversion` | `Infrastructure/Persistence/Configurations` |
| Migration `AddRoomTypesAndRooms` + örnek oda tipleri/odalar | `Infrastructure/Persistence/Migrations`, `Seed/DataSeeder.cs` |
| REST: `/api/v1/hotels`, `/room-types`, `/rooms`, `PATCH /rooms/{id}/status` | `Api/Controllers/V1` |
| MVC: `/Hotels`, `/RoomTypes`, `/Rooms` (liste, filtre, sayfalama, form, durum butonları) | `Mvc/Controllers`, `Mvc/Views` |
| Testler: 42 yeni unit test (toplam 56), 20 yeni integration test (toplam 26) | `tests/` |

---

## Önemli kararlar ve nedenleri

### 1. Oda durum makinesi Domain'de, tek bir tabloda
```
Ready ──► Occupied ──► Dirty ──► Cleaning ──► Ready
  │                      │
  ▼                      ▼
OutOfService ◄───────────┘
  │
  ▼
Maintenance ──► Ready
```
`Room.Status` alanının setter'ı **private**. Durumu değiştirmenin tek yolu `room.ChangeStatus(yeni)`.
Bu metot `RoomStatusTransitions.IsAllowed()` ile kontrol eder. İzin verilmeyen geçişte
`InvalidStateTransitionException` fırlar, API bunu **409 Conflict** olarak döner.

**Neden?** Kural tek yerde. Hiçbir servis, controller veya ekran kuralı atlayamaz
(örn. BR-HK-002: "Dirty oda temizlenmeden Ready yapılamaz").
Doküman 5.2'ye bir geçiş ekledim: **Dirty → OutOfService**. Temizlik sırasında hasar fark edilen oda doğrudan kapatılabilsin diye.

### 2. Durum makinesi ≠ yetki: `RoomStatusPolicy`
İki ayrı soru var:
- *Bu geçiş mantıken mümkün mü?* → Domain (`RoomStatusTransitions`)
- *Bu KULLANICI bu geçişi yapabilir mi?* → Application (`RoomStatusPolicy`)

| Hedef durum | Kim? |
|---|---|
| `Occupied`, `Dirty` | **Kimse elle veremez.** Sadece check-in / check-out (Sprint 7). Aksi halde resepsiyon rezervasyonsuz bir odayı "dolu" gösterebilir. |
| `Cleaning`, `Cleaning → Ready` | HousekeepingStaff, Admin, HotelManager |
| `OutOfService`, `Maintenance`, `Maintenance → Ready` | MaintenanceStaff, Admin, HotelManager |

MVC'de oda listesindeki butonlar da bu iki kuralın kesişiminden üretiliyor. Kullanıcı sadece yapabileceği geçişleri görür.

### 3. Kaynak bazlı yetkilendirme (Doküman 36.2)
Rol kontrolü (`[Authorize(Roles=...)]`) "ne yapabilir?" sorusunu cevaplar. "Hangi otelde?" sorusunu cevaplamaz.
Bunun için 3 yardımcı yazıldı:

| Yardımcı | Ne yapar? | Başka otel için sonuç |
|---|---|---|
| `query.VisibleTo(currentUser)` | Id ile kayıt getirirken sorguya `WHERE HotelId = @benimOtelim` ekler | **404**: kaydın varlığı bile sızmaz |
| `ResolveHotelFilter(hotelId)` | Listelerde hangi otelin verisi döneceğine karar verir | **403** |
| `EnsureCanAccessHotel(hotelId)` | Yeni kayıt oluştururken kullanıcı bu otel adına işlem yapabilir mi? | **403** |

Admin'in `HotelId`'si yoktur ve tüm otelleri görür. `IHotelScoped` arayüzünü uygulayan her entity bu kurallardan otomatik faydalanır.

### 4. Concurrency: RowVersion (Doküman Bölüm 43)
`Room.RowVersion`, SQL Server'ın `rowversion` tipidir ve her UPDATE'te otomatik değişir.
- GET cevabında `rowVersion` (base64) döner.
- PUT isteğinde bu değer geri gönderilir.
- Servis bunu EF Core'a "orijinal değer" olarak verir. EF şu sorguyu üretir:
  `UPDATE Rooms SET ... WHERE Id = @id AND RowVersion = @eski`
- Arada başka biri odayı değiştirdiyse 0 satır etkilenir, `DbUpdateConcurrencyException` fırlar ve API **409** döner.
  MVC'de "Bu kayıt siz formu açtıktan sonra değiştirildi" mesajı görünür.

**Sonuç:** "Son yazan kazanır" sorunu yok. Integration test: `Update_with_stale_row_version_returns_409`.

### 5. Unique kurallar: önce kontrol, sonra index
`(HotelId, RoomNumber)`, `(HotelId, RoomType.Code)` ve `Hotel.Code` için:
1. Servis önce `AnyAsync` ile kontrol eder ve anlaşılır bir **409** mesajı döner.
2. Veritabanında **unique index** de var. Aynı milisaniyede gelen iki istek 1. adımı birlikte geçerse
   index ikinciyi reddeder. `GlobalExceptionHandler` SQL hata kodlarını (2601/2627) da **409**'a çevirir.

Overbooking'de (Sprint 6) aynı "iki katmanlı savunma" fikrini daha güçlü şekilde kullanacağız.

### 6. Doğrulama servislerin içinde (bu sprintteki önemli düzeltme)
Sprint 1'de doğrulama API'deki bir filtredeydi. MVC formları geldiğinde bunun bir hata olduğu ortaya çıktı:
MVC'den gelen istek hiç doğrulanmıyordu. Boş form 500 hatası veriyordu.
Artık her servis kendi validator'ını çağırıyor (`validator.ValidateAndThrowAppAsync(request)`).
API filtresi kaldırıldı. **Kurallar tek yerde, iki arayüz de aynı kurallarla korunuyor.**
Ders: *Doğrulama, iş kuralının bir parçasıdır, UI'ın değil.*

### 7. DELETE = pasif yap
Doküman 21–22: `DELETE /hotels/{id}` ve `DELETE /room-types/{id}` kaydı silmez, `IsActive = false` yapar.
Geçmiş rezervasyonlar bu kayıtlara bağlı olacağı için fiziksel silme veri bütünlüğünü bozar.
Aktif odası olan bir oda tipi pasif yapılamaz (**400**).

### 8. Diğer
- **Check constraint'ler:** `MaxAdults >= 1`, `BasePrice >= 0`. Uygulamada hata olsa bile veritabanı anlamsız veriyi kabul etmez.
- **Index:** `Room(HotelId, RoomTypeId, Status)` (Doküman 17). Müsaitlik ve Room Rack sorguları için.
- **Enum'lar JSON'da isim olarak:** `"status": "Ready"`.
- **DTO projection:** `RoomDto.Projection` bir `Expression`. EF Core bunu SQL'e çevirir ve sadece gereken kolonları çeker.
  AutoMapper yok: ticari lisansa geçti ve elle yazılan eşleme derleme zamanında kontrol edilir.
- **Sıralama:** `sortBy` sadece izin verilen alanlarla çalışır (whitelist). Kullanıcı rastgele kolon adı gönderip sorguyu bozamaz.

---

## Hocanın sorabileceği sorular

**S: Durum kontrolünü neden servis yerine entity'nin içine yazdın?**
C: Kural nesnenin kendisine ait. `Status` private set olduğu için kuralı atlamanın hiçbir yolu yok.
Servise yazsaydım, ileride başka bir servis `room.Status = Ready` yazıp kuralı atlayabilirdi.

**S: Başka otelin odası istenince neden 403 değil de 404?**
C: 403 "böyle bir oda var ama sana yasak" demektir ve bilgi sızdırır. 404 "yok" der.
Doküman 49 iki cevabı da kabul ediyor. Liste filtresinde ise açıkça başka otel istendiği için 403 dönüyoruz.

**S: RowVersion ile pessimistic lock farkı nedir?**
C: Pessimistic lock kaydı okurken kilitler, diğerleri bekler. Bu, form açık kaldığı sürece kilit demek.
Optimistic concurrency (RowVersion) kimseyi bekletmez, sadece çakışma anında ikinci yazanı reddeder.
Web uygulamalarında çakışma nadir olduğu için optimistic yaklaşım tercih edilir.

**S: Unique kontrolünü zaten servis yapıyorsa neden ayrıca index var?**
C: Servis kontrolü ile INSERT arasında başka bir istek araya girebilir (race condition). Index son savunma hattıdır.

**S: Occupied durumunu neden elle verdirmiyorsun?**
C: Occupied, bir rezervasyonun check-in yapılmasının sonucudur. Elle verilirse rezervasyonsuz dolu oda oluşur.
Doluluk raporları ve müsaitlik hesabı yanlış çıkar.
