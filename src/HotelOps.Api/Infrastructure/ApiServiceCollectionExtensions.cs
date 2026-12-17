using System.Text;
using HotelOps.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

namespace HotelOps.Api.Infrastructure;

public static class ApiServiceCollectionExtensions
{
    /// <summary>JWT Bearer doğrulaması (Doküman 36.1).</summary>
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
                  ?? throw new InvalidOperationException("Jwt configuration section is missing.");

        if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < 32)
            throw new InvalidOperationException(
                "Jwt:SigningKey must be at least 32 characters. Set it with the Jwt__SigningKey environment variable.");

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Claim isimlerini olduğu gibi bırak ("sub" -> uzun Microsoft URI'sine çevrilmesin).
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "sub",
                    RoleClaimType = "role",
                };
            });

        services.AddAuthorizationBuilder()
            // NFR-001: Varsayılan olarak HER endpoint giriş ister.
            // Herkese açık olması gereken endpoint (login gibi) açıkça [AllowAnonymous] ile işaretlenir.
            // "Unutulan [Authorize]" yüzünden açık kalan endpoint olmaz.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }

    /// <summary>Swagger / OpenAPI + "Authorize" butonu ile Bearer token girişi (Doküman Bölüm 55).</summary>
    public static IServiceCollection AddSwaggerWithJwt(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "HotelOps API",
                Version = "v1",
                Description = "Otel Yönetim ve Rezervasyon Sistemi. Önce /api/v1/auth/login ile token alın, " +
                              "sonra sağ üstteki Authorize butonuna yapıştırın.",
            });

            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Login'den dönen accessToken değerini girin (başına 'Bearer' yazmayın).",
            });

            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
            });

            var xmlFile = Path.Combine(AppContext.BaseDirectory, "HotelOps.Api.xml");
            if (File.Exists(xmlFile))
                options.IncludeXmlComments(xmlFile);
        });

        return services;
    }
}
