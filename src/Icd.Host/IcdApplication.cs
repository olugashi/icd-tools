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
            options.SerializerOptions.RespectRequiredConstructorParameters = true;
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        });
        // Without this, only the development environment gives a bad request a body.
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        builder.Services.AddSingleton<IProtoCompiler>(new BufTool(BufTool.Locate(buf, AppContext.BaseDirectory)));
        var git = GitStatusReader.Locate(Environment.GetEnvironmentVariable("PATH"), AppContext.BaseDirectory);
        builder.Services.AddSingleton<IGitStatusReader>(new GitStatusReader(git));
        builder.Services.AddSingleton(new GitInitializer(git));
        builder.Services.AddSingleton<IPdfPrinter>(new BrowserPrinter(BrowserPrinter.Locate(Environment.GetEnvironmentVariable("ICD_TOOLS_BROWSER"))));
        builder.Services.AddSingleton<DocumentStore>();
        builder.Services.AddSingleton(new SettingsFile(settingsFile));
        builder.Services.AddSingleton<ProjectStore>();
        builder.Services.AddSingleton<ProjectCatalog>();
        builder.Services.AddSingleton<ProjectSession>();

        var app = builder.Build();
        app.UseExceptionHandler(handler => handler.Run(context =>
        {
            var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
            // A bad request is an IOException too, so it must be checked first.
            var (status, code) = error switch
            {
                BadHttpRequestException bad => (bad.StatusCode, "server.failed"),
                IOException or UnauthorizedAccessException => (StatusCodes.Status500InternalServerError, "file.failed"),
                _ => (StatusCodes.Status500InternalServerError, "server.failed"),
            };
            context.Response.StatusCode = status;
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
