# Sprint 3 + 4 — Misafir ve Fiyat Yönetimi

## Ne yaptık?
- **Guest (misafir)**: CRUD, ad/e-posta/telefon/kimlik ile arama, soft delete (silinen misafir listeden kaybolur ama satır kalır; eski rezervasyonlar bozulmaz).
- **Kimlik maskeleme (KVKK)**: API ve ekranlar kimlik numarasını asla açık döndürmez → `*******8901`. Güncellemede kimlik alanı boş bırakılırsa eski değer korunur.
- **RatePlan**: BAR / BB / NRF gibi planlar. İptal politikası (ücretsiz iptal günü, geç iptal %), depozito %, min/max konaklama planın üstünde.
- **RatePlanPrice**: plan + oda tipi + tarih için günlük fiyat (unique). Tarih aralığına toplu fiyat (upsert). RowVersion ile eşzamanlılık.
- **PriceCalculator (Domain)**: Her gece ayrı fiyatlanır; fiyat yoksa oda tipinin taban fiyatı. İndirim gecelere orantılı dağıtılır, yuvarlama farkı son geceye yazılır, vergi indirimden **sonra** hesaplanır.
- **Fiyat teklifi**: `GET /api/v1/pricing/quote` — rezervasyon öncesi toplamı gösterir (Sprint 5'te rezervasyon aynı hesaplayıcıyı kullanacak).
- **IHotelClock**: "Bugün" otelin saat dilimine göre (İstanbul'daki otel için UTC değil, Europe/Istanbul).

## Hoca sorarsa
- **Neden fiyatı Domain'de hesapladın?** İş kuralı; veritabanından ve HTTP'den bağımsız, birim testle doğrulanabilir. Doküman örnekleri (9750 ve 9900) testte birebir var.
- **Neden decimal?** `double` para için hatalı (0.1+0.2). `decimal(18,2)` ve `MidpointRounding.AwayFromZero`.
- **Gece fiyatlarının toplamı neden tutarlı?** İndirim dağıtımında kalan kuruş son geceye eklenir; testte `Sum(NetAmount) == GrandTotal`.
- **Soft delete neden?** Misafir rezervasyon/fatura geçmişinde referanstır; fiziksel silme raporları bozar. Global query filter ile sorgulardan otomatik gizlenir.
- **Kimlik numarası neden maskeli?** Kişisel veri; ekranda sadece son 4 hane yeterli. Tam değer yalnızca veritabanında.

## Test
- Unit: hesaplayıcı (doküman örnekleri, yuvarlama, indirim > ara toplam), iptal ücreti, min/max gece, maskeleme, validator.
- Integration: maskeleme + kimliği koruma, soft delete → 404, housekeeping → 403, teklif = günlük fiyat + taban fiyat, min konaklama → 400, resepsiyon fiyat değiştiremez → 403.
