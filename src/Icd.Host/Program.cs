using System.Diagnostics;
using Icd.Host;
using Icd.Host.Projects;

// Options: --port <number>, --browser <true|false>
var options = new ConfigurationBuilder().AddCommandLine(args).Build();
var fixedPort = options.GetValue<int?>("port");
var settings = Environment.GetEnvironmentVariable("ICD_TOOLS_SETTINGS") ?? Workspace.DefaultSettingsFile;
var buf = Environment.GetEnvironmentVariable("ICD_TOOLS_BUF");

for (var port = fixedPort ?? 8080; ; port++)
{
    var app = IcdApplication.Create(port, settings, buf);
    try
    {
        await app.StartAsync();
    }
    catch (IOException) when (fixedPort is null && port < 8100)
    {
        // Another program uses this port. Try the next one.
        await app.DisposeAsync();
        continue;
    }

    var url = $"http://127.0.0.1:{port}";
    Console.WriteLine($"icd-tools is running at {url}");
    Console.WriteLine("Close this window to stop it.");
    if (options.GetValue("browser", true))
    {
        OpenBrowser(url);
    }

    await app.WaitForShutdownAsync();
    return;
}

static void OpenBrowser(string url)
{
    try
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
    catch (Exception e) when (e is System.ComponentModel.Win32Exception or PlatformNotSupportedException)
    {
        // The address is on the screen, so the user can open it.
    }
}
