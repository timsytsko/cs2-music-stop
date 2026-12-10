using System.Net;
using System.Text.Json;
using Cs2MusicStop;
using Cs2MusicStop.Core;

const int port = 32123;
const int maxBodyBytes = 64 * 1024;
const string path = "/gsi";

var builder = WebApplication.CreateSlimBuilder();
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
builder.WebHost.PreferHostingUrls(false);
builder.WebHost.ConfigureKestrel(options =>
{
    options.Configure(new ConfigurationBuilder().Build(), reloadOnChange: false);
    options.Listen(IPAddress.Loopback, port);
    options.Limits.MaxRequestBodySize = maxBodyBytes;
    options.AddServerHeader = false;
});

var app = builder.Build();
var playback = new SpotifyPlayback(new WindowsMediaSessions(), message => app.Logger.LogInformation("{PlaybackMessage}", message));
var controller = new RoundController(playback);

app.MapPost(path, AcceptSnapshotAsync);
app.Logger.LogInformation("Waiting for Counter-Strike 2 GSI at http://127.0.0.1:{Port}{Path}.", port, path);
await app.RunAsync();

async Task<IResult> AcceptSnapshotAsync(HttpRequest request, CancellationToken cancellationToken)
{
    if (request.Host.Host != "127.0.0.1")
        return Results.BadRequest();

    if (!request.HasJsonContentType())
        return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);

    if (request.ContentLength > maxBodyBytes)
        return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

    GameSnapshot snapshot;
    try
    {
        using var document = await JsonDocument.ParseAsync(request.Body, new JsonDocumentOptions { MaxDepth = 32 }, cancellationToken);
        if (!GameSnapshot.TryParse(document.RootElement, out snapshot))
            return Results.BadRequest();
    }
    catch (JsonException)
    {
        return Results.BadRequest();
    }

    await controller.ApplyAsync(snapshot);
    return Results.NoContent();
}
