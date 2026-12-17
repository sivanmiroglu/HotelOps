using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HotelOps.Infrastructure.Persistence;

/// <summary>
/// Sadece "dotnet ef migrations add ..." komutu için kullanılır.
/// Komut Api/Mvc projesini ayağa kaldırmak zorunda kalmadan DbContext'i buradan oluşturur.
/// Bağlantı dizesi sadece migration'ı üretmek için gerekiyor, veritabanına bağlanılmaz.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__HotelOps")
            ?? "Server=localhost,1433;Database=HotelOps;User Id=sa;Password=HotelOps_Dev_123!;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new AppDbContext(options);
    }
}
