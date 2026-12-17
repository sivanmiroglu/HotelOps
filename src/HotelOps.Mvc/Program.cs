using HotelOps.Application;
using HotelOps.Infrastructure;
using HotelOps.Infrastructure.Persistence;
using HotelOps.Mvc.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

// --- Katmanlar (API ile aynı servisleri kullanır) ---
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// --- Cookie Authentication (Doküman FR-001: MVC'de cookie) ---
builder.Services
    .AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "HotelOps.Auth";
    options.Cookie.HttpOnly = true;               // JavaScript cookie'yi okuyamaz (XSS koruması)
    options.Cookie.SameSite = SameSiteMode.Lax;   // Başka sitelerden gelen POST'larda gönderilmez (CSRF koruması)
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8); // Bir vardiya
    options.SlidingExpiration = true;
});

builder.Services.AddAuthorizationBuilder()
    // Varsayılan: her sayfa giriş ister. Login gibi açık sayfalar [AllowAnonymous] ile işaretlenir.
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddControllersWithViews(options =>
{
    // Tüm POST formlarında anti-forgery token kontrolü (CSRF koruması).
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<AppExceptionFilter>();
    // Doğrulama kuralları tek yerde: Application'daki FluentValidation validator'ları.
    // MVC'nin "nullable olmayan string zorunludur" varsayılanını kapatıyoruz ki aynı hata iki kez, iki farklı dilde çıkmasın.
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});

builder.Services.AddScoped<LookupService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();
app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

await app.InitializeDatabaseAsync();
await app.RunAsync();
