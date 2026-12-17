namespace HotelOps.Application.Features.Auth;

/// <summary>
/// API için kimlik doğrulama. Implementasyon Infrastructure'da çünkü ASP.NET Identity'ye (UserManager) ihtiyaç duyar.
/// </summary>
public interface IAuthService
{
    /// <summary>E-posta/parola doğrularsa JWT üretir; doğrulamazsa UnauthorizedException fırlatır.</summary>
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    Task<UserInfoDto> GetUserInfoAsync(string userId, CancellationToken cancellationToken = default);
}
