using System.Text.Json;
using CivicAssist.Api.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CivicAssist.Api.Tests.Unit;

public class GlobalExceptionHandlerTests
{
    public static TheoryData<Exception, int> Cases => new()
    {
        { new NotFoundException("Request 5 was not found."), 404 },
        { new ConflictException("Already closed."), 409 },
        { new BusinessRuleException("Bad transition."), 422 },
        { new ServiceUnavailableException("AI down."), 503 },
        { new InvalidOperationException("secret connection string here"), 500 },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Maps_exceptions_to_problem_details(Exception exception, int expectedStatus)
    {
        var (status, body) = await HandleAsync(exception);

        Assert.Equal(expectedStatus, status);
        Assert.Equal(expectedStatus, body.GetProperty("status").GetInt32());
        Assert.True(body.TryGetProperty("title", out _));
    }

    [Fact]
    public async Task Domain_errors_expose_their_message()
    {
        var (_, body) = await HandleAsync(new BusinessRuleException("Cannot change status from Closed to Open."));
        Assert.Equal("Cannot change status from Closed to Open.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Unexpected_errors_never_leak_internal_details()
    {
        var (_, body) = await HandleAsync(new InvalidOperationException("Server=prod;Password=hunter2"));
        Assert.DoesNotContain("hunter2", body.GetRawText());
        Assert.False(body.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String);
    }

    private static async Task<(int Status, JsonElement Body)> HandleAsync(Exception exception)
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();

        var handler = new GlobalExceptionHandler(
            services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<GlobalExceptionHandler>.Instance);

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);
        Assert.True(handled);

        context.Response.Body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(context.Response.Body);
        return (context.Response.StatusCode, doc.RootElement.Clone());
    }
}
