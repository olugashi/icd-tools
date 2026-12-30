using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Icd.Host;
using Microsoft.AspNetCore.Builder;

namespace Icd.Integration.Tests;

/// <summary>Requirements ICD-002, ICD-010, ICD-011 and ICD-030, through the API that the UI uses.</summary>
public sealed class ApiTests : IDisposable
{
    private readonly TestProject _project = TestProject.FromExample();
    private readonly string _settings = Path.Combine(Path.GetTempPath(), $"icd-{Guid.NewGuid():N}", "settings.json");
    private readonly WebApplication _app;
    private readonly HttpClient _client;

    public ApiTests()
    {
        _app = IcdApplication.Create(0, _settings, Environment.GetEnvironmentVariable("ICD_TOOLS_BUF"));
        _app.StartAsync().GetAwaiter().GetResult();
        _client = new HttpClient { BaseAddress = new Uri(_app.Urls.Single()) };
    }

    public void Dispose()
    {
        _client.Dispose();
        _app.StopAsync().GetAwaiter().GetResult();
        foreach (var file in Directory.EnumerateFiles(_project.Root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        _project.Dispose();
    }

    [Fact]
    public async Task Project_outside_git_is_refused()
    {
        var response = await Open(confirmed: true);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("git.not_a_repository", (await Json(response))["errors"]![0]!["code"]!.GetValue<string>());
    }

    [Fact]
    public async Task Changes_must_be_confirmed()
    {
        Git("init", "--quiet");

        Assert.Equal(HttpStatusCode.Conflict, (await Open(confirmed: false)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Open(confirmed: true)).StatusCode);
    }

    [Fact]
    public async Task Projects_are_listed_from_the_selected_folder()
    {
        await _client.PutAsJsonAsync("/api/root", new { path = _project.Root });

        var projects = (await _client.GetFromJsonAsync<JsonArray>("/api/projects"))!;

        Assert.Equal("Ground Station", Assert.Single(projects)!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Draft_can_be_checked_saved_and_published()
    {
        CommitAll();
        var project = await Json(await Open(confirmed: false));
        var draft = project["check"]!["draft"]!;
        draft["modules"]![1]!["messages"]![0]!["fields"]!.AsArray().Add(new JsonObject { ["name"] = "heading", ["type"] = "double" });

        var check = await Json(await _client.PostAsJsonAsync("/api/project/check", new { draft }));
        var saved = await Json(await _client.PutAsJsonAsync("/api/project", new { draft = check["draft"], revision = project["revision"] }));
        var published = await Json(await _client.PostAsJsonAsync("/api/project/publish", new { version = "1.1.0", revision = saved["revision"] }));

        Assert.Contains("double heading = 4;", check["previews"]!["proto/navigation/v1/navigation.proto"]!.GetValue<string>());
        Assert.Equal("1.1.0", check["suggestedVersion"]!.GetValue<string>());
        Assert.Contains("double heading = 4;", _project.Read("proto/navigation/v1/navigation.proto"));
        Assert.Equal("1.1.0", published["version"]!.GetValue<string>());
        Assert.Empty(published["check"]!["changes"]!.AsArray());
    }

    [Fact]
    public async Task New_project_outside_a_repository_gets_its_own()
    {
        var parent = Path.Combine(_project.Root, "parent");
        Directory.CreateDirectory(parent);

        var created = await _client.PostAsJsonAsync("/api/projects", new { parent, folder = "new-project", name = "New" });
        var directory = Path.Combine(parent, "new-project");
        var opened = await _client.PostAsJsonAsync("/api/project/open", new { directory, confirmed = true });

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.True(File.Exists(Path.Combine(directory, "icd.json")));
        Assert.False(Directory.Exists(Path.Combine(parent, ".git")));
        Assert.Equal("main", (await Json(opened))["git"]!["branch"]!.GetValue<string>());
    }

    [Fact]
    public async Task New_project_inside_a_repository_uses_that_repository()
    {
        var parent = Path.Combine(_project.Root, "parent");
        Directory.CreateDirectory(parent);
        Git("init", "--quiet");

        var created = await _client.PostAsJsonAsync("/api/projects", new { parent, folder = "new-project", name = "New" });

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.True(File.Exists(Path.Combine(parent, "new-project", "icd.json")));
        Assert.False(Directory.Exists(Path.Combine(parent, "new-project", ".git")));
    }

    [Fact]
    public async Task Export_needs_a_repository_and_remembers_the_folder()
    {
        CommitAll();
        await Open(confirmed: false);
        var target = Directory.CreateTempSubdirectory("icd-export-").FullName;
        var request = new { folder = target, languages = new[] { "csharp" } };

        var refused = await _client.PostAsJsonAsync("/api/project/export", request);
        Git("init", "--quiet", target);
        var exported = await Json(await _client.PostAsJsonAsync("/api/project/export", request));
        var options = await Json(await _client.GetAsync("/api/project/export"));

        Assert.Equal("export.not_a_repository", (await Json(refused))["errors"]![0]!["code"]!.GetValue<string>());
        Assert.Equal("1.0.0", exported["version"]!.GetValue<string>());
        Assert.True(File.Exists(Path.Combine(target, "csharp", "GroundStation.Icd.csproj")));
        Assert.Equal(target, options["folder"]!.GetValue<string>());
        Assert.Equal("ground-station-icd", options["languages"]![1]!["package"]!.GetValue<string>());
    }

    [Fact]
    public async Task Folders_of_requests_are_kept_without_a_separator_at_the_end()
    {
        CommitAll();
        var opened = await Json(await _client.PostAsJsonAsync(
            "/api/project/open", new { directory = _project.Root + Path.DirectorySeparatorChar, confirmed = false }));
        var state = await Json(await _client.GetAsync("/api/state"));

        Assert.Equal(_project.Root, opened["directory"]!.GetValue<string>());
        Assert.Equal(_project.Root, state["openProject"]!.GetValue<string>());
    }

    [Fact]
    public async Task Request_with_a_missing_property_is_a_bad_request()
    {
        var response = await _client.PutAsJsonAsync("/api/root", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("server.failed", (await Json(response))["errors"]![0]!["code"]!.GetValue<string>());
    }

    [Fact]
    public async Task Property_with_a_default_can_be_missing()
    {
        CommitAll();

        var response = await _client.PostAsJsonAsync("/api/project/open", new { directory = _project.Root });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("Host", "evil.example")]
    [InlineData("Origin", "http://evil.example")]
    [InlineData("Sec-Fetch-Site", "cross-site")]
    public async Task Request_from_another_site_is_rejected(string header, string value)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/state");
        request.Headers.TryAddWithoutValidation(header, value);

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public void Server_listens_on_the_loopback_address_only()
    {
        Assert.StartsWith("http://127.0.0.1:", Assert.Single(_app.Urls));
    }

    private Task<HttpResponseMessage> Open(bool confirmed) =>
        _client.PostAsJsonAsync("/api/project/open", new { directory = _project.Root, confirmed });

    private static async Task<JsonNode> Json(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<JsonNode>())!;

    private void CommitAll()
    {
        Git("init", "--quiet");
        Git("add", "--all");
        Git("-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false", "commit", "--quiet", "--message", "first");
    }

    private void Git(params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("git", arguments) { WorkingDirectory = _project.Root })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }
}
