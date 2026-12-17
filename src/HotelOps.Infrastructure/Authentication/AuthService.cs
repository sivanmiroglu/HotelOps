using FluentValidation;
using HotelOps.Application.Common.Exceptions;
using HotelOps.Application.Common.Validation;
using HotelOps.Application.Features.Auth;
using HotelOps.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace HotelOps.Infrastructure.Authentication;

public sealed class AuthService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IJwtTokenGenerator tokenGenerator,
    IValidator<LoginRequest> validator,
    ILogger<AuthService> logger) : IAuthService
{
    // Güvenlik: "Bu e-posta yok" ile "parola yanlış" ayrımını dışarıya söylemeyiz.
    // Aksi halde saldırgan hangi e-postaların sistemde kayıtlı olduğunu öğrenebilir.
    private const string InvalidCredentials = "Invalid email or password.";

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);

        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null || !user.IsActive)
        {
            // Not: Parolayı ASLA loglamıyoruz (Doküman Bölüm 37), sadece e-posta.
            logger.LogWarning("Login failed for {Email}: user not found or inactive", request.Email);
            throw new UnauthorizedException(InvalidCredentials);
        }

        // lockoutOnFailure: true -> art arda hatalı denemede hesap geçici kilitlenir (brute-force koruması).
        var result = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            logger.LogWarning("Login failed for {Email}: account locked out", request.Email);
            throw new UnauthorizedException("Account is temporarily locked. Please try again later.");
        }

        if (!result.Succeeded)
        {
            logger.LogWarning("Login failed for {Email}: wrong password", request.Email);
            throw new UnauthorizedException(InvalidCredentials);
        }

        var roles = await userManager.GetRolesAsync(user);
        var (token, expiresAt) = tokenGenerator.Generate(user, roles);

        logger.LogInformation("User {UserId} logged in via API", user.Id);

        return new LoginResponse(token, expiresAt, ToDto(user, roles));
    }

    public async Task<UserInfoDto> GetUserInfoAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId)
                   ?? throw new NotFoundException("User", userId);

        var roles = await userManager.GetRolesAsync(user);
        return ToDto(user, roles);
    }

    private static UserInfoDto ToDto(ApplicationUser user, IList<string> roles) =>
        new(user.Id, user.Email!, user.FullName, user.HotelId, roles.ToArray());
}
