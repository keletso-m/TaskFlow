using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace TaskFlow.IntegrationTests;

public record TestUser(HttpClient Client, Guid Id, string Email);

public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17").Build();

    public ApiFactory()
    {
        _db.StartAsync().GetAwaiter().GetResult();

        // Program.cs reads these while building, so environment variables are the reliable way to override them.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", _db.GetConnectionString());
        Environment.SetEnvironmentVariable("Jwt__Key", new string('k', 48));
        Environment.SetEnvironmentVariable("Jwt__Issuer", "TaskFlow");
        Environment.SetEnvironmentVariable("Jwt__Audience", "TaskFlow.Clients");

        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
    }

    private record AuthResult(Guid UserId, string Email, string Token);

    public async Task<TestUser> CreateUserAsync(string displayName = "Test")
    {
        var client = CreateClient();
        var email = $"{Guid.NewGuid():N}@test.com";

        var res = await client.PostAsJsonAsync("/api/auth/register",
            new { email, password = "Passw0rd123", displayName });
        res.EnsureSuccessStatusCode();

        var auth = (await res.Content.ReadFromJsonAsync<AuthResult>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return new TestUser(client, auth.UserId, email);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _db.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
