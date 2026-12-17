using HotelOps.Infrastructure.Persistence.Seed;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HotelOps.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>
    /// Uygulama açılırken:
    ///  1. Database:ApplyMigrationsOnStartup = true ise bekleyen migration'ları uygular (veritabanı yoksa oluşturur),
    ///  2. Database:SeedDemoData = true ise örnek verileri ekler.
    /// İkisi de sadece appsettings.Development.json'da açık. Production'da migration'lar
    /// CI/CD hattında kontrollü şekilde uygulanır, uygulama kendi kendine şema değiştirmez.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IHost app, CancellationToken cancellationToken = default)
    {
        var configuration = app.Services.GetRequiredService<IConfiguration>();
        var migrate = configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup");
        var seed = configuration.GetValue<bool>("Database:SeedDemoData");
        if (!migrate && !seed)
            return;

        using var scope = app.Services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DatabaseInitializer));
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (migrate)
            await MigrateWithRetryAsync(db, logger, cancellationToken);

        if (seed)
            await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync(cancellationToken);
    }

    /// <summary>
    /// "docker compose up" sonrası SQL Server'ın tamamen açılması 10-30 saniye sürebilir.
    /// Bu sürede uygulama başlatılırsa hemen patlamasın diye birkaç kez tekrar deniyoruz.
    /// </summary>
    private static async Task MigrateWithRetryAsync(AppDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        const int maxAttempts = 10;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                logger.LogInformation("Applying database migrations (attempt {Attempt}/{Max})", attempt, maxAttempts);
                await db.Database.MigrateAsync(cancellationToken);
                logger.LogInformation("Database is up to date");
                return;
            }
            catch (SqlException ex) when (attempt < maxAttempts)
            {
                logger.LogWarning("SQL Server is not ready yet ({Message}). Retrying in 3 seconds...", ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
            }
        }
    }
}
