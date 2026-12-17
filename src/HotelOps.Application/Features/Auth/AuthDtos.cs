namespace HotelOps.Application.Features.Auth;

/// <summary>POST /api/v1/auth/login isteği (Doküman 20.1).</summary>
public sealed record LoginRequest(string Email, string Password);

/// <summary>Giriş başarılıysa dönen cevap.</summary>
public sealed record LoginResponse(string AccessToken, DateTime ExpiresAt, UserInfoDto User);

public sealed record UserInfoDto(
    string Id,
    string Email,
    string FullName,
    long? HotelId,
    IReadOnlyCollection<string> Roles);
