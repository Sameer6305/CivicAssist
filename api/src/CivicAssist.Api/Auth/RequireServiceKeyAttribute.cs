using System.Security.Cryptography;
using System.Text;
using CivicAssist.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace CivicAssist.Api.Auth;

/// <summary>
/// Machine-to-machine auth for internal endpoints: the caller must send the shared AI_SERVICE_KEY in X-Service-Key.
/// Fails closed when no key is configured. Uses a constant-time comparison.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireServiceKeyAttribute : Attribute, IAuthorizationFilter
{
    public const string HeaderName = "X-Service-Key";

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var expected = context.HttpContext.RequestServices.GetRequiredService<IOptions<AiServiceOptions>>().Value.ServiceKey;
        var provided = context.HttpContext.Request.Headers[HeaderName].ToString();

        if (string.IsNullOrEmpty(expected) || !FixedTimeEquals(expected, provided))
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Missing or invalid service key"
            }) { StatusCode = StatusCodes.Status401Unauthorized };
        }
    }

    private static bool FixedTimeEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
