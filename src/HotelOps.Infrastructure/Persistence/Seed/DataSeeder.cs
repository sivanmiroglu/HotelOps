using HotelOps.Domain.Common;
using HotelOps.Domain.Entities;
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
