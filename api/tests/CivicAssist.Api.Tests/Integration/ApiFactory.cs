using System.Net.Http.Headers;
using System.Net.Http.Json;
using CivicAssist.Api.Data;
using CivicAssist.Api.Dtos;
using CivicAssist.Api.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CivicAssist.Api.Tests.Integration;

/// <summary>
/// Boots the real API in memory against a throwaway SQL Server database (CivicAssist_Tests), recreated per run.
/// Uses the same migrations, stored procedures and seed data as development.
/// Set REQUIRE_SQL=true (as CI does) to fail instead of skip when SQL Server is unreachable.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestDatabase = "CivicAssist_Tests";
    public bool SqlAvailable { get; private set; }
    public string? UnavailableReason { get; private set; }

    private readonly string? _connectionString = BuildConnectionString();

    private static string? BuildConnectionString()
    {
        DotEnv.Load();
        var baseCs = Environment.GetEnvironmentVariable("ConnectionStrings__Sql")
                     ?? Environment.GetEnvironmentVariable("SQL_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(baseCs)) return null;
        return new SqlConnectionStringBuilder(baseCs) { InitialCatalog = TestDatabase, ConnectTimeout = 5 }.ConnectionString;
    }

    public async ValueTask InitializeAsync()
    {
        if (_connectionString is null)
        {
            UnavailableReason = "No SQL connection string (SQL_CONNECTION_STRING) configured.";
        }
        else
        {
            try
            {
                var options = new DbContextOptionsBuilder<CivicDbContext>().UseSqlServer(_connectionString).Options;
                await using var db = new CivicDbContext(options);
                await db.Database.EnsureDeletedAsync(); // fresh database every run; the app migrates + seeds on start
                SqlAvailable = true;
            }
            catch (SqlException ex)
            {
                UnavailableReason = $"SQL Server unreachable: {ex.Message}";
            }
        }

        if (!SqlAvailable && Environment.GetEnvironmentVariable("REQUIRE_SQL") == "true")
            throw new InvalidOperationException(UnavailableReason);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development"); // runs migrations + seed on startup
        builder.UseSetting("ConnectionStrings:Sql", _connectionString ?? "");
        builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-at-least-32-bytes!");
        builder.UseSetting("AI_SERVICE_URL", "http://127.0.0.1:9"); // nothing listens here: AI is "down"
        builder.UseSetting("AI_SERVICE_KEY", "test");
    }

    public void SkipIfNoSql() => Assert.SkipUnless(SqlAvailable, UnavailableReason ?? "SQL Server not available");

    public async Task<HttpClient> LoginAsync(string email)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = DbSeeder.DevPassword });
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(TestJson.Options);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.Token);
        return client;
    }

    /// <summary>New requests are triaged in the background; wait for that to finish before editing them.</summary>
    public async Task<RequestDetailDto> WaitForTriageAsync(int requestId)
    {
        var staff = await LoginAsync("admin@city.local");
        for (var attempt = 0; attempt < 40; attempt++)
        {
            var detail = await staff.GetFromJsonAsync<RequestDetailDto>($"/api/requests/{requestId}", TestJson.Options);
            if (detail!.Request.TriageStatus != Domain.TriageStatus.Pending) return detail;
            await Task.Delay(250);
        }
        throw new TimeoutException($"Request {requestId} was not triaged within 10 seconds.");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}

public static class TestJson
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };
}
