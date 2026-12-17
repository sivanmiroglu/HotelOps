using HotelOps.Application.Common.Models;
using HotelOps.Application.Features.Hotels;
using HotelOps.Application.Features.Rooms;
using HotelOps.Application.Features.RoomTypes;
using HotelOps.IntegrationTests.Infrastructure;

namespace HotelOps.IntegrationTests.Inventory;

internal static class InventoryTestHelpers
{
    public static async Task<long> GetHotelIdAsync(HttpClient adminClient, string code, CancellationToken ct)
    {
        var hotels = await adminClient.GetJsonAsync<PagedResult<HotelDto>>($"/api/v1/hotels?search={code}", ct);
        return hotels!.Items.Single(h => h.Code == code).Id;
    }

    /// <summary>Testler aynı veritabanını paylaştığı için her test kendi benzersiz kodunu üretir.</summary>
    public static string UniqueCode(string prefix) => $"{prefix}{Guid.NewGuid():N}"[..12].ToUpperInvariant();

    public static async Task<RoomTypeDto> CreateRoomTypeAsync(HttpClient client, long hotelId, CancellationToken ct)
    {
        var response = await client.PostJsonAsync("/api/v1/room-types", new CreateRoomTypeRequest(
            hotelId, "Test Type", UniqueCode("T"), null, BaseCapacity: 2, MaxAdults: 2, MaxChildren: 1, "1 Double", 1000m), ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadAsync<RoomTypeDto>(ct))!;
    }

    public static async Task<RoomDto> CreateRoomAsync(HttpClient client, long hotelId, long roomTypeId, CancellationToken ct)
    {
        var response = await client.PostJsonAsync("/api/v1/rooms",
            new CreateRoomRequest(hotelId, roomTypeId, UniqueCode("R")[..8], "9", null), ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadAsync<RoomDto>(ct))!;
    }
}
