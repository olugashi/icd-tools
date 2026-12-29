using System.Net;

var builder = WebApplication.CreateBuilder(args);

// Loopback only: other computers must not be able to connect.
builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 8080));

var app = builder.Build();
app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.Run();
