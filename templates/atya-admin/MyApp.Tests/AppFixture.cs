using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

[assembly: AssemblyFixture(typeof(MyApp.Tests.AppFixture))]

namespace MyApp.Tests;

/// <summary>The app on a fresh PostgreSQL database, shared by all tests.</summary>
public sealed class AppFixture : IAsyncLifetime
{
    private const string AdminEmail = "admin@example.test";
    private readonly string _password = $"Pw-{Guid.NewGuid():N}";
    private PostgreSqlContainer? _container;
    private WebApplicationFactory<Program>? _factory;
    private string? _skipReason;

    internal WebApplicationFactory<Program> Factory
    {
        get
        {
            Assert.SkipWhen(_skipReason is not null, _skipReason ?? string.Empty);
            return _factory!;
        }
    }

    public async ValueTask InitializeAsync()
    {
        // TEST_POSTGRES: a server you already have (the user needs CREATEDB). Without it, a container.
        string? server = Environment.GetEnvironmentVariable("TEST_POSTGRES");
        if (string.IsNullOrEmpty(server))
        {
            try
            {
                _container = new PostgreSqlBuilder("postgres:17").Build();
                await _container.StartAsync();
                server = _container.GetConnectionString();
            }
            catch (Exception exception) when (Environment.GetEnvironmentVariable("CI") is null)
            {
                _skipReason = $"PostgreSQL needs Docker: {exception.Message}";
                return;
            }
        }

        // A database of its own; the app creates it, with all its schemas, at startup.
        string connectionString = new NpgsqlConnectionStringBuilder(server) { Database = $"test_{Guid.NewGuid():N}" }.ConnectionString;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Admin", connectionString);
            builder.UseSetting("Admin:Bootstrap:Email", AdminEmail);
            builder.UseSetting("Admin:Bootstrap:Password", _password);
            builder.UseSetting("Admin:Email:Smtp:Host", "");
        });

        // Start the app now. Test classes run in parallel; each would otherwise start its own copy on the same new database.
        _ = _factory.Server;
    }

    /// <summary>A client signed in as the first administrator.</summary>
    internal async Task<HttpClient> SignInAsAdminAsync()
    {
        HttpClient client = Factory.CreateClient();
        // Every state-changing admin request needs this header.
        client.DefaultRequestHeaders.Add("X-Atya-Admin", "1");
        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/admin/auth/login",
            new { email = AdminEmail, password = _password },
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }
}
