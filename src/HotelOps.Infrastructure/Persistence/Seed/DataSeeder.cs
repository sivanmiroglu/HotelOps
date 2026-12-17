using HotelOps.Application.Common.Interfaces;
using HotelOps.Domain.Pricing;
using HotelOps.Domain.Common;
using HotelOps.Domain.Entities;
using HotelOps.Domain.Enums;
using HotelOps.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelOps.Infrastructure.Persistence.Seed;

/// <summary>
/// Geliştirme ortamı için örnek veri (Doküman Bölüm 50).
/// Idempotent'tir: kaç kez çalışırsa çalışsın aynı kaydı iki kez eklemez,
/// çünkü her kayıttan önce "zaten var mı?" diye bakar.
/// </summary>
public sealed class DataSeeder(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    TimeProvider timeProvider,
    ILogger<DataSeeder> logger)
{
    /// <summary>Tüm demo kullanıcılarının parolası. Sadece Development içindir!</summary>
    public const string DemoPassword = "Password123!";

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await SeedRolesAsync();
        var (istanbul, antalya) = await SeedHotelsAsync(cancellationToken);
        await SeedUsersAsync(istanbul, antalya);
        await SeedRoomInventoryAsync(istanbul, antalya, cancellationToken);
        await SeedRatePlansAsync(cancellationToken);
        await SeedGuestsAsync(cancellationToken);
        await SeedDemoOperationsAsync(istanbul, cancellationToken);
    }

    private async Task SeedRolesAsync()
    {
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
                logger.LogInformation("Seeded role {Role}", role);
            }
        }
    }

    private async Task<(Hotel Istanbul, Hotel Antalya)> SeedHotelsAsync(CancellationToken cancellationToken)
    {
        var istanbul = await EnsureHotelAsync(new Hotel
        {
            Name = "HotelOps Istanbul",
            Code = "IST01",
            Address = "Istiklal Cad. No:1, Beyoglu, Istanbul",
            Phone = "+90 212 000 00 01",
            Email = "istanbul@hotelops.local",
            CheckInTime = new TimeOnly(14, 0),
            CheckOutTime = new TimeOnly(12, 0),
            CurrencyCode = "TRY",
            TaxRate = 0.10m,
            TimeZoneId = "Europe/Istanbul",
        }, cancellationToken);

        // İkinci otel: "Bir resepsiyonist başka otelin verisini değiştirebiliyor mu?" (Doküman Bölüm 60)
        // sorusunu test edebilmek için gerekli.
        var antalya = await EnsureHotelAsync(new Hotel
        {
            Name = "HotelOps Antalya",
            Code = "AYT01",
            Address = "Konyaalti Sahil Yolu No:10, Antalya",
            Phone = "+90 242 000 00 02",
            Email = "antalya@hotelops.local",
            CheckInTime = new TimeOnly(14, 0),
            CheckOutTime = new TimeOnly(11, 0),
            CurrencyCode = "TRY",
            TaxRate = 0.10m,
            TimeZoneId = "Europe/Istanbul",
        }, cancellationToken);

        return (istanbul, antalya);
    }

    private async Task<Hotel> EnsureHotelAsync(Hotel hotel, CancellationToken cancellationToken)
    {
        var existing = await db.Hotels.FirstOrDefaultAsync(h => h.Code == hotel.Code, cancellationToken);
        if (existing is not null)
            return existing;

        db.Hotels.Add(hotel);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded hotel {HotelCode}", hotel.Code);
        return hotel;
    }

    /// <summary>Doküman 50.3 ve 50.4: örnek oda tipleri ve odalar.</summary>
    private async Task SeedRoomInventoryAsync(Hotel istanbul, Hotel antalya, CancellationToken ct)
    {
        if (await db.RoomTypes.AnyAsync(ct))
            return;

        var standard = NewRoomType(istanbul, "Standard", "STD", "1 Double or 2 Single", baseCapacity: 2, maxAdults: 2, maxChildren: 1, 3000m);
        var deluxe = NewRoomType(istanbul, "Deluxe", "DLX", "1 King", baseCapacity: 2, maxAdults: 3, maxChildren: 2, 4250m);
        var suite = NewRoomType(istanbul, "Suite", "STE", "1 King + Sofa Bed", baseCapacity: 2, maxAdults: 4, maxChildren: 2, 7500m);
        var aytStandard = NewRoomType(antalya, "Standard", "STD", "1 Double", baseCapacity: 2, maxAdults: 2, maxChildren: 1, 2800m);
        var aytFamily = NewRoomType(antalya, "Family Room", "FAM", "1 Double + 2 Single", baseCapacity: 4, maxAdults: 4, maxChildren: 3, 5200m);

        db.RoomTypes.AddRange(standard, deluxe, suite, aytStandard, aytFamily);

        db.Rooms.AddRange(
            NewRoom(standard, "101", "1"), NewRoom(standard, "102", "1"), NewRoom(standard, "103", "1"),
            NewRoom(deluxe, "201", "2"), NewRoom(deluxe, "202", "2"),
            NewRoom(suite, "301", "3"),
            NewRoom(aytStandard, "101", "1"), NewRoom(aytStandard, "102", "1"),
            NewRoom(aytFamily, "201", "2"));

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded room types and rooms");

        static RoomType NewRoomType(Hotel hotel, string name, string code, string bed,
            int baseCapacity, int maxAdults, int maxChildren, decimal basePrice) => new()
        {
            Hotel = hotel, Name = name, Code = code, BedInfo = bed,
            BaseCapacity = baseCapacity, MaxAdults = maxAdults, MaxChildren = maxChildren, BasePrice = basePrice,
        };

        static Room NewRoom(RoomType type, string number, string floor) => new()
        {
            Hotel = type.Hotel, RoomType = type, RoomNumber = number, Floor = floor,
        };
    }

    /// <summary>
    /// Her otel için 3 plan + önümüzdeki 120 gün için tarih bazlı fiyatlar (Doküman FR-013/FR-014).
    /// BAR fiyatı: hafta içi taban fiyat, Cuma-Cumartesi geceleri +%15. Böylece "fiyat günden güne değişiyor" senaryosu hazır.
    /// </summary>
    private async Task SeedRatePlansAsync(CancellationToken ct)
    {
        if (await db.RatePlans.AnyAsync(ct))
            return;

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        foreach (var hotel in await db.Hotels.ToListAsync(ct))
        {
            var bar = new RatePlan
            {
                Hotel = hotel, Name = "Flexible (Room Only)", Code = "BAR", IsRefundable = true,
                FreeCancellationDays = 2, LateCancellationFeePercent = 0.50m, RequiredDepositPercent = 0m,
                CancellationPolicy = "Girişe 2 gün kalaya kadar ücretsiz iptal, sonrasında toplam tutarın %50'si.",
            };
            var bb = new RatePlan
            {
                Hotel = hotel, Name = "Bed & Breakfast", Code = "BB", IsRefundable = true,
                FreeCancellationDays = 3, LateCancellationFeePercent = 1m, RequiredDepositPercent = 0.30m,
                CancellationPolicy = "Girişe 3 gün kalaya kadar ücretsiz iptal. %30 kapora check-in öncesi zorunludur.",
            };
            var nrf = new RatePlan
            {
                Hotel = hotel, Name = "Non-Refundable", Code = "NRF", IsRefundable = false, MinimumStay = 2,
                RequiredDepositPercent = 1m, CancellationPolicy = "İade edilemez. En az 2 gece. Tamamı peşin ödenir.",
            };
            db.RatePlans.AddRange(bar, bb, nrf);

            foreach (var type in await db.RoomTypes.Where(t => t.HotelId == hotel.Id).ToListAsync(ct))
            {
                for (var d = today; d < today.AddDays(120); d = d.AddDays(1))
                {
                    var weekend = d.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday;
                    var barPrice = Math.Round(type.BasePrice * (weekend ? 1.15m : 1m), 0);
                    db.RatePlanPrices.Add(new RatePlanPrice { RatePlan = bar, RoomTypeId = type.Id, Date = d, Price = barPrice });
                    db.RatePlanPrices.Add(new RatePlanPrice { RatePlan = bb, RoomTypeId = type.Id, Date = d, Price = barPrice + 600m });
                    db.RatePlanPrices.Add(new RatePlanPrice { RatePlan = nrf, RoomTypeId = type.Id, Date = d, Price = Math.Round(barPrice * 0.85m, 0) });
                }
            }
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded rate plans and daily prices");
    }

    private async Task SeedGuestsAsync(CancellationToken ct)
    {
        if (await db.Guests.AnyAsync(ct))
            return;

        db.Guests.AddRange(
            new Guest { FirstName = "Mehmet", LastName = "Yilmaz", Email = "mehmet.yilmaz@example.com", Phone = "+90 532 000 0001",
                        IdentityType = IdentityType.NationalId, IdentityNumber = "10000000146", Nationality = "TR", BirthDate = new DateOnly(1985, 4, 12) },
            new Guest { FirstName = "Elif", LastName = "Sahin", Email = "elif.sahin@example.com", Phone = "+90 533 000 0002",
                        IdentityType = IdentityType.NationalId, IdentityNumber = "20000000222", Nationality = "TR", BirthDate = new DateOnly(1990, 9, 3) },
            new Guest { FirstName = "John", LastName = "Smith", Email = "john.smith@example.com", Phone = "+44 7700 900001",
                        IdentityType = IdentityType.Passport, IdentityNumber = "GB1234567", Nationality = "GB" },
            new Guest { FirstName = "Anna", LastName = "Muller", Email = "anna.muller@example.com", Nationality = "DE" }); // kimliği eksik: check-in testleri için

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded guests");
    }

    /// <summary>
    /// Demo senaryosu için bugüne göre rezervasyonlar: çıkış yapmış, içeride, bugün gelecek (biri kimliksiz),
    /// iptal edilmiş, ileri tarihli; kirli oda + temizlik görevi; arızalı (satış dışı) oda.
    /// </summary>
    private async Task SeedDemoOperationsAsync(Hotel hotel, CancellationToken ct)
    {
        if (await db.Reservations.AnyAsync(ct))
            return;

        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(hotel.TimeZoneId)).DateTime);
        var utcNow = now.UtcDateTime;
        var bar = await db.RatePlans.FirstAsync(p => p.HotelId == hotel.Id && p.Code == "BAR", ct);
        var types = await db.RoomTypes.Where(t => t.HotelId == hotel.Id).ToDictionaryAsync(t => t.Code, ct);
        var rooms = await db.Rooms.Where(r => r.HotelId == hotel.Id).ToDictionaryAsync(r => r.RoomNumber, ct);
        var guests = await db.Guests.ToDictionaryAsync(g => g.FirstName, ct);
        var numbers = new DocumentNumberGenerator(db);

        async Task<Reservation> Book(string guest, string type, int fromDay, int nights, string? room = null)
        {
            var t = types[type];
            var checkIn = today.AddDays(fromDay);
            var prices = await db.RatePlanPrices.Where(p => p.RatePlanId == bar.Id && p.RoomTypeId == t.Id && p.Date >= checkIn && p.Date < checkIn.AddDays(nights))
                .ToDictionaryAsync(p => p.Date, p => p.Price, ct);
            var r = new Reservation
            {
                HotelId = hotel.Id, GuestId = guests[guest].Id, RoomTypeId = t.Id, RatePlanId = bar.Id, CheckInDate = checkIn,
                CheckOutDate = checkIn.AddDays(nights), Adults = 2, CurrencyCode = hotel.CurrencyCode, RoomId = room is null ? null : rooms[room].Id,
                ReservationNumber = await numbers.NextAsync(DocumentSequence.Reservation, checkIn.Year, ct),
            };
            r.ApplyPrice(PriceCalculator.Calculate(PriceCalculator.StayDates(checkIn, r.CheckOutDate)
                .Select(d => (d, prices.TryGetValue(d, out var p) ? p : t.BasePrice)).ToList(), 0m, hotel.TaxRate));
            db.Reservations.Add(r);
            return r;
        }

        void Pay(Reservation r, decimal amount) => r.Payments.Add(new Payment
        {
            HotelId = hotel.Id, Method = PaymentMethod.CreditCard, Status = PaymentStatus.Completed, Amount = amount, ProcessedAt = utcNow, Reference = "DEMO",
        });

        var past = await Book("Mehmet", "STD", -7, 3, "101");
        past.Confirm(utcNow); past.CheckIn(utcNow); Pay(past, past.GrandTotal); past.CheckOut(utcNow);

        var inHouse = await Book("Elif", "DLX", -1, 3, "201");
        inHouse.Confirm(utcNow); inHouse.CheckIn(utcNow); Pay(inHouse, Math.Round(inHouse.GrandTotal * 0.3m, 2));
        rooms["201"].ChangeStatus(RoomStatus.Occupied);

        (await Book("John", "STD", 0, 3, "102")).Confirm(utcNow);   // bugün gelecek, oda atanmış
        (await Book("Anna", "STE", 0, 1)).Confirm(utcNow);          // bugün gelecek, kimlik eksik → check-in hatası demosu
        (await Book("Elif", "STD", 5, 2)).Confirm(utcNow);
        var cancelled = await Book("Mehmet", "DLX", 10, 2);
        cancelled.Cancel("Plans changed", 0m, utcNow);

        // Kirli oda + temizlik görevi; arızalı oda.
        rooms["103"].ChangeStatus(RoomStatus.Occupied);
        rooms["103"].ChangeStatus(RoomStatus.Dirty);
        db.HousekeepingTasks.Add(new HousekeepingTask
        {
            HotelId = hotel.Id, RoomId = rooms["103"].Id, Type = HousekeepingTaskType.CheckoutCleaning, Priority = 1, ScheduledDate = today, Notes = "Demo check-out cleaning",
        });
        rooms["202"].ChangeStatus(RoomStatus.OutOfService);
        db.MaintenanceTickets.Add(new MaintenanceTicket
        {
            HotelId = hotel.Id, RoomId = rooms["202"].Id, Title = "Klima çalışmıyor", Description = "Misafir şikayeti", Priority = 1, BlocksRoom = true,
        });

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded demo reservations and operations");
    }

    private async Task SeedUsersAsync(Hotel istanbul, Hotel antalya)
    {
        await EnsureUserAsync("admin@hotelops.local", "Sistem", "Yoneticisi", null, Roles.Admin);
        await EnsureUserAsync("manager@hotelops.local", "Murat", "Demir", istanbul.Id, Roles.HotelManager);
        await EnsureUserAsync("reception@hotelops.local", "Ayse", "Kaya", istanbul.Id, Roles.Receptionist);
        await EnsureUserAsync("housekeeping@hotelops.local", "Fatma", "Celik", istanbul.Id, Roles.HousekeepingStaff);
        await EnsureUserAsync("maintenance@hotelops.local", "Ali", "Yildiz", istanbul.Id, Roles.MaintenanceStaff);

        // Başka otelin resepsiyonisti: kaynak bazlı yetkilendirme testleri için.
        await EnsureUserAsync("reception.antalya@hotelops.local", "Zeynep", "Aksoy", antalya.Id, Roles.Receptionist);
    }

    private async Task EnsureUserAsync(string email, string firstName, string lastName, long? hotelId, string role)
    {
        if (await userManager.FindByEmailAsync(email) is not null)
            return;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = firstName,
            LastName = lastName,
            HotelId = hotelId,
            IsActive = true,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
        };

        var result = await userManager.CreateAsync(user, DemoPassword);
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Could not seed user {email}: {string.Join(", ", result.Errors.Select(e => e.Description))}");

        await userManager.AddToRoleAsync(user, role);
        logger.LogInformation("Seeded user {Email} with role {Role}", email, role);
    }
}
