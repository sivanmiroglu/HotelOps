# Sprint 9 + 10 — Operasyon, Raporlar ve Kalite

## Ne yaptık?
- **Housekeeping**: görev listesi (öncelik/tarih sırası, "bana atananlar"), yönetici görev açar ve personele atar, personel **Başla** (oda Dirty → Cleaning) ve **Tamamla** (Cleaning → Ready). Personel başkasına atanmış görevi başlatamaz (403). Check-out otomatik görev açar (Sprint 7-8).
- **Bakım (MaintenanceTicket)**: her personel arıza açabilir. "Odayı satıştan çıkar" seçilirse oda **OutOfService** olur ve **müsaitlikten düşer**. Teknisyen başlatır (Maintenance) → çözer (Ready). Dolu oda satıştan çıkarılamaz.
- **Dashboard**: bugünkü doluluk, müsait/kirli/satış dışı oda, giriş/çıkış, bugünkü tahsilat, açık görevler, son 30 gün KPI.
- **Performans raporu**: tarih aralığı için doluluk, **ADR**, **RevPAR**, oda geliri, iptal ve no-show oranı, günlük tablo.
- **Loglama**: her isteğe `X-Correlation-Id` (cevap başlığında da döner), log scope'unda; her istek için metot/yol/durum/süre logu. Servislerde yapılandırılmış log (`{ReservationNumber}` gibi alanlar). Kişisel veri (kimlik no) loglanmaz.
- **Demo verisi**: bugüne göre rezervasyonlar, kirli oda, arızalı oda (README "Demo senaryosu").
- **Testler**: toplam 82 unit + 45 integration (gerçek SQL Server, Testcontainers).

## KPI formülleri (hoca kesin sorar)
| KPI | Formül | Örnek (testteki) |
|---|---|---|
| Doluluk | satılan oda-gece / satılabilir oda-gece | 3 / 4 = %75 |
| ADR | oda geliri / satılan oda-gece | 3000 / 3 = 1000 |
| RevPAR | oda geliri / satılabilir oda-gece (= ADR × doluluk) | 3000 / 4 = 750 |
| İptal oranı | iptal / giriş tarihi aralıkta olan rezervasyon | 1 / 4 = %25 |

- Oda geliri **vergisiz** ve indirim düşülmüş; ek harcamalar (minibar) oda gelirine dahil değil (sektör standardı).
- Pending rezervasyon satılmış sayılmaz; Confirmed/CheckedIn/CheckedOut sayılır.
- Basitleştirme: satılabilir oda sayısı anlık envanterden alınır (oda durum tarihçesi tutulmuyor). Gerçek sistemde gece kapanışında (night audit) günlük snapshot alınır.

## Hoca sorarsa
- **Neden oda durumlarını servisler değiştiriyor, kullanıcı değil?** Occupied/Dirty sistem durumları (check-in/out); Cleaning/Ready temizlik akışından; OutOfService/Maintenance bakım akışından. Her geçiş Domain'deki durum makinesinden geçer ve audit log'a yazılır.
- **Correlation id ne işe yarar?** Kullanıcı hata ekranındaki id'yi verir, loglarda o isteğin tüm satırları bulunur.
- **Raporları neden ReservationNights'tan hesaplıyorsun?** Fiyat snapshot'ı orada; fiyat planı sonradan değişse de geçmiş gelir değişmez.
