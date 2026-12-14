using CivicAssist.Api.Auth;
using CivicAssist.Api.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CivicAssist.Api.Tests.Unit;

public class AuthTests
{
    private static readonly JwtOptions Options = new()
    {
        Issuer = "test-issuer",
        Audience = "test-audience",
        SigningKey = "a-test-signing-key-that-is-at-least-32-bytes-long",
        ExpiryMinutes = 30
    };

    [Fact]
    public void Token_contains_identity_and_role_claims_and_expiry()
    {
        var user = new User { Id = 42, Email = "staff@city.local", FullName = "Test Staff", Role = UserRole.Staff };

        var (token, expiresAt) = new TokenService(Microsoft.Extensions.Options.Options.Create(Options)).CreateToken(user);
        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);

        Assert.Equal("42", jwt.Subject);
        Assert.Equal("Staff", jwt.GetClaim(CivicClaims.Role).Value);
        Assert.Equal("Test Staff", jwt.GetClaim(CivicClaims.Name).Value);
        Assert.Equal("test-issuer", jwt.Issuer);
        Assert.Contains("test-audience", jwt.Audiences);
        Assert.InRange(expiresAt, DateTime.UtcNow.AddMinutes(29), DateTime.UtcNow.AddMinutes(31));
    }

    [Fact]
    public void Password_hasher_round_trips_and_rejects_wrong_password()
    {
        var hasher = new Microsoft.AspNetCore.Identity.PasswordHasher<User>();
        var user = new User { Email = "x@test", FullName = "X" };
        var hash = hasher.HashPassword(user, "Passw0rd!");

        Assert.NotEqual("Passw0rd!", hash);
        Assert.NotEqual(Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed,
            hasher.VerifyHashedPassword(user, hash, "Passw0rd!"));
        Assert.Equal(Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed,
            hasher.VerifyHashedPassword(user, hash, "wrong"));
    }
}
