using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Icd.Host;
using Microsoft.AspNetCore.Builder;

namespace Icd.Integration.Tests;

/// <summary>Requirements ICD-010, ICD-011 and ICD-030, through the API that the UI uses.</summary>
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
    public async Task Project_opens_from_any_folder_and_is_listed_the_next_time()
    {
        var opened = await Open();
        var projects = (await _client.GetFromJsonAsync<JsonArray>("/api/projects"))!;

        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        Assert.Equal(_project.Root, Assert.Single(projects)!["directory"]!.GetValue<string>());
        Assert.Equal(Path.GetFileName(_project.Root), projects[0]!["folder"]!.GetValue<string>());
        Assert.False(Directory.Exists(Path.Combine(_project.Root, ".git")));
    }

    [Fact]
    public async Task Folder_without_a_project_does_not_open()
    {
        var response = await _client.PostAsJsonAsync("/api/project/open", new { directory = Path.Combine(_project.Root, "proto") });

        Assert.Equal("project.file_missing", (await Json(response))["errors"]![0]!["code"]!.GetValue<string>());
    }

    [Fact]
    public async Task Projects_are_listed_from_the_selected_folder()
    {
        await _client.PutAsJsonAsync("/api/root", new { path = _project.Root });

        var projects = (await _client.GetFromJsonAsync<JsonArray>("/api/projects"))!;

        Assert.Equal("Ground Station", Assert.Single(projects)!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Removed_project_keeps_its_files_and_is_listed_again_after_opening_it()
    {
        await _client.PutAsJsonAsync("/api/root", new { path = _project.Root });
        var before = _project.Snapshot();

        var removed = await _client.PutAsJsonAsync("/api/projects/removed", new { directory = _project.Root, removed = true });
        var after = (await _client.GetFromJsonAsync<JsonArray>("/api/projects"))!;
        await Open();
        var again = (await _client.GetFromJsonAsync<JsonArray>("/api/projects"))!;

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.True(Assert.Single(after)!["removed"]!.GetValue<bool>());
        Assert.False(Assert.Single(again)!["removed"]!.GetValue<bool>());
        Assert.Equal(before, _project.Snapshot());
    }

    [Fact]
    public async Task Draft_can_be_checked_saved_and_published()
    {
        var project = await Json(await Open());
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

    [Theory]
    [InlineData("missing")]
    [InlineData("empty")]
    [InlineData("readme")]
    public async Task New_project_is_created_in_the_chosen_folder(string state)
    {
        var directory = Path.Combine(_project.Root, "new");
        if (state != "missing")
        {
            Directory.CreateDirectory(directory);
        }

        if (state == "readme")
        {
            File.WriteAllText(Path.Combine(directory, "README.md"), "mine");
        }

        var created = await _client.PostAsJsonAsync("/api/projects", new { directory, name = "New" });
        var opened = await _client.PostAsJsonAsync("/api/project/open", new { directory });

        Assert.Equal(directory, (await Json(created))["path"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        Assert.False(Directory.Exists(Path.Combine(directory, ".git")));
        Assert.Equal(state == "readme", File.Exists(Path.Combine(directory, "README.md")));
    }

    [Fact]
    public async Task New_project_does_not_replace_a_project_or_create_more_than_one_folder()
    {
        var before = _project.Snapshot();

        var used = await _client.PostAsJsonAsync("/api/projects", new { directory = _project.Root, name = "New" });
        var deep = await _client.PostAsJsonAsync("/api/projects", new { directory = Path.Combine(_project.Root, "a", "b"), name = "New" });
        var relative = await _client.PostAsJsonAsync("/api/projects", new { directory = "new", name = "New" });

        Assert.Equal("project.folder_in_use", (await Json(used))["errors"]![0]!["code"]!.GetValue<string>());
        Assert.Equal("folder.not_found", (await Json(deep))["errors"]![0]!["code"]!.GetValue<string>());
        Assert.Equal("folder.not_found", (await Json(relative))["errors"]![0]!["code"]!.GetValue<string>());
        Assert.Equal(before, _project.Snapshot());
    }

    [Fact]
    public async Task Export_writes_to_any_folder_and_remembers_it()
    {
        await Open();
        var target = Directory.CreateTempSubdirectory("icd-export-").FullName;

        var exported = await Json(await _client.PostAsJsonAsync("/api/project/export", new { folder = target, languages = new[] { "csharp" } }));
        var options = await Json(await _client.GetAsync("/api/project/export"));

        Assert.Equal("1.0.0", exported["version"]!.GetValue<string>());
        Assert.True(File.Exists(Path.Combine(target, "csharp", "GroundStation.Icd.csproj")));
        Assert.Equal(target, options["folder"]!.GetValue<string>());
        Assert.Equal("ground-station-icd", options["languages"]![1]!["package"]!.GetValue<string>());
    }

    [Fact]
    public async Task Folders_of_requests_are_kept_without_a_separator_at_the_end()
    {
        var opened = await Json(await _client.PostAsJsonAsync(
            "/api/project/open", new { directory = _project.Root + Path.DirectorySeparatorChar }));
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

    private Task<HttpResponseMessage> Open() =>
        _client.PostAsJsonAsync("/api/project/open", new { directory = _project.Root });

    private static async Task<JsonNode> Json(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<JsonNode>())!;
}
