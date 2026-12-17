using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HotelOps.IntegrationTests.Infrastructure;

/// <summary>API ile aynı JSON ayarları (enum'lar string olarak).</summary>
public static class TestJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static Task<T?> ReadAsync<T>(this HttpContent content, CancellationToken ct) =>
        content.ReadFromJsonAsync<T>(Options, ct);

    public static Task<HttpResponseMessage> PostJsonAsync<T>(this HttpClient client, string url, T body, CancellationToken ct) =>
        client.PostAsJsonAsync(url, body, Options, ct);

    public static Task<HttpResponseMessage> PutJsonAsync<T>(this HttpClient client, string url, T body, CancellationToken ct) =>
        client.PutAsJsonAsync(url, body, Options, ct);

    public static Task<HttpResponseMessage> PatchJsonAsync<T>(this HttpClient client, string url, T body, CancellationToken ct) =>
        client.PatchAsJsonAsync(url, body, Options, ct);

    public static Task<T?> GetJsonAsync<T>(this HttpClient client, string url, CancellationToken ct) =>
        client.GetFromJsonAsync<T>(url, Options, ct);
}
