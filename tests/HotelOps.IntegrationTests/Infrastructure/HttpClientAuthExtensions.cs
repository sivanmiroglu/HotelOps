using System.Net.Http.Headers;
using System.Net.Http.Json;
using HotelOps.Application.Features.Auth;

namespace HotelOps.IntegrationTests.Infrastructure;

public static class TestUsers
{
    public const string Password = "Password123!";
    public const string Admin = "admin@hotelops.local";
    public const string Manager = "manager@hotelops.local";
    public const string Reception = "reception@hotelops.local";
    public const string Housekeeping = "housekeeping@hotelops.local";
    public const string Maintenance = "maintenance@hotelops.local";
    public const string ReceptionAntalya = "reception.antalya@hotelops.local";
}

public static class HttpClientAuthExtensions
{
    /// <summary>Verilen kullanıcıyla login olur ve Authorization header'ını ayarlar.</summary>
    public static async Task<HttpClient> AsUserAsync(this HttpClient client, string email, CancellationToken ct = default)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, TestUsers.Password), ct);
        response.EnsureSuccessStatusCode();

        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
        return client;
    }
}
