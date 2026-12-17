using HotelOps.Application.Common.Interfaces;
using HotelOps.Application.Features.Auth;
using HotelOps.Infrastructure.Authentication;
using HotelOps.Infrastructure.Identity;
using HotelOps.Infrastructure.Persistence;
using HotelOps.Infrastructure.Persistence.Interceptors;
using HotelOps.Infrastructure.Persistence.Seed;
using HotelOps.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HotelOps.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Infrastructure servislerini kaydeder. Hem Api hem Mvc bunu çağırır.
    /// Authentication şeması (JWT veya Cookie) burada DEĞİL, her uygulamanın kendi Program.cs'inde seçilir.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("HotelOps")
            ?? throw new InvalidOperationException(
                "Connection string 'HotelOps' is missing. Set ConnectionStrings__HotelOps environment variable or appsettings.");

        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();

        // --- EF Core ---
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName));
            options.AddInterceptors(sp.GetRequiredService<AuditableEntityInterceptor>());
        });
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        // --- ASP.NET Core Identity ---
        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager()
            .AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>()
            .AddDefaultTokenProviders();

        // --- JWT üretimi (doğrulama Api/Program.cs'te) ---
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IAuthService, AuthService>();

        services.AddScoped<IInventoryLock, InventoryLock>();
        services.AddScoped<IDocumentNumberGenerator, DocumentNumberGenerator>();
        services.AddSingleton<IPaymentGateway, FakePaymentGateway>();
        services.AddScoped<IUserDirectory, UserDirectory>();

        services.AddScoped<DataSeeder>();

        return services;
    }
}
