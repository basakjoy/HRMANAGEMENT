using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using HrManagement.Application.DTOs;
using HrManagement.Domain.Abstractions;
using HrManagement.Tests.TestHelpers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HrManagement.Tests.Integration;

public sealed class HrApiWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"hr_test_{Guid.NewGuid():N}.db");

    public FakeClock Clock { get; } = CreateWednesdayClock();

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static FakeClock CreateWednesdayClock()
    {
        var clock = new FakeClock(DateTime.UtcNow);
        clock.SetCompanyLocal(new DateOnly(2026, 12, 9), new TimeOnly(9, 0)); // Wednesday
        return clock;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "Sqlite",
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
                ["Seed:Enabled"] = "true",
                ["Jwt:Secret"] = "INTEGRATION_TEST_SECRET_KEY_AT_LEAST_32_CHARS_LONG!",
                ["Company:GeofenceEnabled"] = "false",
                ["RateLimiting:LoginPermitLimit"] = "1000"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);

            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.TokenValidationParameters.LifetimeValidator = (notBefore, expires, _, _) =>
                {
                    var now = Clock.UtcNow;
                    if (notBefore.HasValue && now < notBefore.Value.AddSeconds(-10))
                        return false;
                    if (expires.HasValue && now > expires.Value.AddSeconds(10))
                        return false;
                    return true;
                };
            });
        });
    }

    public async Task<AuthResponse> LoginAsAsync(HttpClient client, string email, string password = "Demo@12345")
    {
        var resp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password), JsonOptions);
        resp.EnsureSuccessStatusCode();
        var auth = (await resp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return auth;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { /* ignore */ }
        }
    }
}
