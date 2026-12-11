using System.Security.Claims;
using System.Text;
using CivicAssist.Api.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CivicAssist.Api.Auth;

public sealed class TokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _opt = options.Value;

    public (string Token, DateTime ExpiresAt) CreateToken(User user)
    {
        var expires = DateTime.UtcNow.AddMinutes(_opt.ExpiryMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_opt.SigningKey));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _opt.Issuer,
            Audience = _opt.Audience,
            Expires = expires,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim(CivicClaims.UserId, user.Id.ToString()),
                new Claim(CivicClaims.Email, user.Email),
                new Claim(CivicClaims.Name, user.FullName),
                new Claim(CivicClaims.Role, user.Role.ToString())
            ])
        };

        return (new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }
}

public static class CivicClaims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";
}

public static class Roles
{
    public const string Citizen = nameof(UserRole.Citizen);
    public const string Staff = nameof(UserRole.Staff);
}

public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(CivicClaims.UserId)
                  ?? throw new InvalidOperationException("Authenticated user has no 'sub' claim."));

    public static bool IsStaff(this ClaimsPrincipal user) => user.IsInRole(Roles.Staff);
}
