using System.Diagnostics;
using System.Net;
using Icd.Host;
using Icd.Host.Projects;

// Options: --port <number>, --browser <true|false>, --address <IP address, only for a container>
var options = new ConfigurationBuilder().AddCommandLine(args).Build();
var fixedPort = options.GetValue<int?>("port");
var address = IPAddress.Parse(options["address"] ?? "127.0.0.1");
var settings = Environment.GetEnvironmentVariable("PROTO_ICD_SETTINGS") ?? SettingsFile.DefaultPath;
var buf = Environment.GetEnvironmentVariable("PROTO_ICD_BUF");

for (var port = fixedPort ?? 8080; ; port++)
{
    var app = IcdApplication.Create(port, settings, buf, address);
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
    Console.WriteLine($"proto-icd is running at {url}");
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
