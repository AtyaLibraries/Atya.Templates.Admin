using System.Net;
using Xunit;

namespace MyApp.Tests;

public sealed class StartupTests(AppFixture app)
{
    [Fact]
    public async Task The_app_starts_and_is_ready()
    {
        using HttpClient client = app.Factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/health/ready", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
