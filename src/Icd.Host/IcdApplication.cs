using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Icd.Core;
using Icd.Host.Api;
using Icd.Host.Git;
using Icd.Host.Projects;
using Icd.Host.Tools;
using Microsoft.AspNetCore.Diagnostics;

namespace Icd.Host;

/// <summary>Builds the web application.</summary>
public static class IcdApplication
{
    /// <param name="port">The port on the loopback address. Use 0 for any free port.</param>
    /// <param name="settingsFile">Where the user's settings are stored.</param>
    public static WebApplication Create(int port, string settingsFile, string? buf = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
        builder.Logging.SetMinimumLevel(LogLevel.Warning);

        // Loopback only: other computers must not be able to connect.
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, port));

        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.RespectNullableAnnotations = true;
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        });
        builder.Services.AddSingleton<IProtoCompiler>(new BufTool(BufTool.Locate(buf, AppContext.BaseDirectory)));
        builder.Services.AddSingleton<IGitStatusReader>(new GitStatusReader(GitStatusReader.Locate(Environment.GetEnvironmentVariable("PATH"), AppContext.BaseDirectory)));
        builder.Services.AddSingleton(new SettingsFile(settingsFile));
        builder.Services.AddSingleton<ProjectStore>();
        builder.Services.AddSingleton<ProjectCatalog>();
        builder.Services.AddSingleton<ProjectSession>();

        var app = builder.Build();
        app.UseExceptionHandler(handler => handler.Run(context =>
        {
            var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            var code = error is IOException or UnauthorizedAccessException ? "file.failed" : "server.failed";
            return context.Response.WriteAsJsonAsync(new ErrorResponse([new Issue(code, "", error?.Message ?? "")]));
        }));
        app.UseLocalRequestGuard();
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.MapIcdApi();
        app.MapFallbackToFile("index.html");
        return app;
    }
}
