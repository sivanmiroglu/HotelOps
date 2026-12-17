using System.Text.Json.Serialization;
using HotelOps.Api.Infrastructure;
using HotelOps.Application;
using HotelOps.Infrastructure;
using HotelOps.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// --- Katmanlar ---
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// --- Web API ---
builder.Services
    // Validation controller'da değil, Application servislerinin içinde yapılır: API ve MVC aynı kuralları kullanır.
    .AddControllers()
    // Enum'lar JSON'da sayı yerine isim olarak: "status": "Ready" (Doküman 18.2 örneğindeki gibi).
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails(options =>
{
    // Her hata cevabına traceId ekle: kullanıcı hata bildirirken bu ID ile loglarda arama yapılır.
    options.CustomizeProblemDetails = ctx =>
        ctx.ProblemDetails.Extensions["traceId"] = System.Diagnostics.Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddSwaggerWithJwt();
builder.Services.AddHealthChecks();

var app = builder.Build();

// --- HTTP pipeline (sıra önemlidir!) ---
app.UseMiddleware<HotelOps.Api.Infrastructure.CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages(); // 401/403/404 gibi gövdesiz cevaplar da ProblemDetails olarak döner

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.DocumentTitle = "HotelOps API");
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection(); // Doküman Bölüm 37: production'da HTTPS zorunlu
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous().ExcludeFromDescription();

await app.InitializeDatabaseAsync();
await app.RunAsync();
