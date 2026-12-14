using System.Text;
using System.Text.Json.Serialization;
using CivicAssist.Api.Auth;
using CivicAssist.Api.Data;
using CivicAssist.Api.Domain;
using CivicAssist.Api.Errors;
using CivicAssist.Api.GraphQL;
using HotChocolate.Types.Descriptors;
using CivicAssist.Api.Infrastructure;
using CivicAssist.Api.Services;
using CivicAssist.Api.Services.Triage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

DotEnv.Load();

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Database ----------
var connectionString = config.GetConnectionString("Sql")
    ?? config["SQL_CONNECTION_STRING"]
    ?? throw new InvalidOperationException("Set ConnectionStrings__Sql or SQL_CONNECTION_STRING.");

builder.Services.AddDbContext<CivicDbContext>(o =>
    o.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(3)));

// ---------- Auth (JWT bearer) ----------
builder.Services.AddOptions<JwtOptions>()
    .Bind(config.GetSection(JwtOptions.SectionName))
    .PostConfigure(o => o.SigningKey = string.IsNullOrEmpty(o.SigningKey) ? config["JWT_SIGNING_KEY"] ?? "" : o.SigningKey)
    .Validate(o => Encoding.UTF8.GetByteCount(o.SigningKey) >= 32, "JWT signing key must be at least 32 bytes.")
    .ValidateOnStart();

var jwt = config.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
var signingKey = string.IsNullOrEmpty(jwt.SigningKey) ? config["JWT_SIGNING_KEY"] ?? "" : jwt.SigningKey;

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // keep short claim names: sub, role, name
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            NameClaimType = CivicClaims.Name,
            RoleClaimType = CivicClaims.Role,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });
builder.Services.AddAuthorization();

// ---------- Application services ----------
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<RequestService>();
builder.Services.AddScoped<LookupService>();
builder.Services.AddScoped<DashboardService>();

// ---------- Python AI service (typed HttpClient via IHttpClientFactory) ----------
builder.Services.AddOptions<AiServiceOptions>()
    .Configure(o =>
    {
        o.BaseUrl = config["AI_SERVICE_URL"] ?? o.BaseUrl;
        o.ServiceKey = config["AI_SERVICE_KEY"] ?? o.ServiceKey;
    });
builder.Services.AddHttpClient<AiServiceClient>((sp, http) =>
{
    var ai = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AiServiceOptions>>().Value;
    http.BaseAddress = new Uri(ai.BaseUrl);
    http.DefaultRequestHeaders.Add("X-Service-Key", ai.ServiceKey);
    http.Timeout = TimeSpan.FromSeconds(90); // PDF embedding and LLM calls can be slow
});

// ---------- AI triage: queue (singleton) -> worker (hosted service) -> TriageService (scoped) -> agent ----------
builder.Services.AddSingleton<ITriageQueue, TriageQueue>();
builder.Services.AddScoped<ITriageAgent>(sp => sp.GetRequiredService<AiServiceClient>());
builder.Services.AddScoped<TriageService>();
builder.Services.AddHostedService<TriageWorker>();

// ---------- Errors ----------
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
    ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// ---------- Web ----------
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddCors(o => o.AddPolicy("web", p => p
    .WithOrigins(config.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:4200"])
    .AllowAnyHeader()
    .AllowAnyMethod()));

builder.Services.AddOpenApi(o => o.AddDocumentTransformer((doc, _, _) =>
{
    doc.Components ??= new OpenApiComponents();
    doc.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    doc.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste the token from POST /api/auth/login"
    };
    doc.Security ??= [];
    doc.Security.Add(new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", doc)] = [] });
    return Task.CompletedTask;
}));

// ---------- GraphQL (Hot Chocolate) ----------
builder.Services
    .AddGraphQLServer()
    .AddAuthorization()
    .AddQueryType<Query>()
    .AddType<UserType>()
    .AddType<ServiceRequestType>()
    .AddConvention<INamingConventions>(new CivicNamingConventions())
    .AddProjections()
    .AddFiltering()
    .AddSorting()
    // Error filters live in Hot Chocolate's schema container; take the logger from the app's root container.
    .AddErrorFilter(sp => new GraphQLErrorFilter(
        sp.GetRootServiceProvider().GetRequiredService<ILogger<GraphQLErrorFilter>>()))
    .AddMaxExecutionDepthRule(8)
    .ModifyRequestOptions(o => o.IncludeExceptionDetails = builder.Environment.IsDevelopment());

builder.Services.AddHealthChecks().AddDbContextCheck<CivicDbContext>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "CivicAssist API"));
}

// Development always migrates + seeds. Other environments (e.g. Docker Compose) opt in via
// Database__MigrateOnStartup / Database__SeedDemoData. A real deployment would run migrations as a release step.
var isDev = app.Environment.IsDevelopment();
if (isDev || config.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<CivicDbContext>();
    await db.Database.MigrateAsync();
    if (isDev || config.GetValue<bool>("Database:SeedDemoData"))
        await DbSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>());
}

app.UseCors("web");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGraphQL(); // POST /graphql (and the Nitro IDE on GET in development)
app.MapHealthChecks("/health");

app.Run();

public partial class Program;
