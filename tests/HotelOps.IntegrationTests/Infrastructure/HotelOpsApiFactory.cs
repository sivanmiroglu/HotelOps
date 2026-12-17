using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(HotelOps.IntegrationTests.Infrastructure.HotelOpsApiFactory))]

namespace HotelOps.IntegrationTests.Infrastructure;

/// <summary>
/// Tüm integration testlerinin paylaştığı test sunucusu (Doküman Bölüm 49).
///  - Testcontainers ile Docker'da GERÇEK bir SQL Server açar (in-memory sahte DB değil;
///    transaction, unique index, RowVersion gibi davranışlar ancak gerçek DB'de test edilebilir).
///  - WebApplicationFactory ile API'yi bellekte ayağa kaldırır; HTTP istekleri ağ yerine doğrudan uygulamaya gider.
///  - Uygulama açılırken migration + seed çalışır, yani demo kullanıcılar hazırdır.
/// Bu sınıf AssemblyFixture olduğu için tüm test çalıştırması boyunca bir kez oluşturulur.
/// </summary>
public sealed class HotelOpsApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlContainer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    public async ValueTask InitializeAsync()
    {
        await _sqlContainer.StartAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // UseSetting, Program.cs config'i okumadan önce uygulanır.
        var connectionString = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sqlContainer.GetConnectionString())
        {
            InitialCatalog = "HotelOpsTests",
        }.ConnectionString;

        builder.UseSetting("ConnectionStrings:HotelOps", connectionString);
        builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-that-is-long-enough-123456");
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "true");
        builder.UseSetting("Database:SeedDemoData", "true");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlContainer.DisposeAsync();
    }
}
