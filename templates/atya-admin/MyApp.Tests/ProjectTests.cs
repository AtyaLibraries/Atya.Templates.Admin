using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MyApp.Tests;

public sealed class ProjectTests(AppFixture app)
{
    private const string Url = "/api/admin/projects";

    [Fact]
    public async Task A_new_project_appears_in_the_list()
    {
        CancellationToken cancel = TestContext.Current.CancellationToken;
        using HttpClient admin = await app.SignInAsAdminAsync();
        string name = $"Project {Guid.NewGuid():N}";

        using HttpResponseMessage created = await admin.PostAsJsonAsync(Url, new { name, status = "planned" }, cancel);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        JsonElement page = await admin.GetFromJsonAsync<JsonElement>($"{Url}?search={Uri.EscapeDataString(name)}", cancel);
        JsonElement row = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal(name, row.GetProperty("name").GetString());
        Assert.Equal("planned", row.GetProperty("status").GetString());
    }
}
