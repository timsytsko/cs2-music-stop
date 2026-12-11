using System.Net;
using System.Text.Json;
using Cs2MusicStop.Core;
using Microsoft.Extensions.Hosting;

namespace Cs2MusicStop;

internal static class Program
{
    private const int Port = 32123;
    private const int MaxBodyBytes = 64 * 1024;
    private const string GsiPath = "/gsi";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--headless", StringComparer.Ordinal))
            return RunHeadlessAsync().GetAwaiter().GetResult();

        ApplicationConfiguration.Initialize();
        using var desktop = new DesktopApplication();
        Application.Run(desktop);
        return desktop.ExitCode;
    }

    private static async Task<int> RunHeadlessAsync()
    {
        await using var app = BuildHost(out var controller);
        try
        {
            await app.StartAsync();
            await app.WaitForShutdownAsync();
            return 0;
        }
        catch (Exception error)
        {
            app.Logger.LogError(error, "The CS2 GSI host failed.");
            return 1;
        }
        finally
        {
            await controller.SetEnabledAsync(false);
        }
    }

    internal static WebApplication BuildHost(out RoundController controller, Action<string>? reportPlayback = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        builder.WebHost.PreferHostingUrls(false);
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Configure(new ConfigurationBuilder().Build(), reloadOnChange: false);
            options.Listen(IPAddress.Loopback, Port);
            options.Limits.MaxRequestBodySize = MaxBodyBytes;
            options.AddServerHeader = false;
        });

        var app = builder.Build();
        var playback = new SpotifyPlayback(new WindowsMediaSessions(), message =>
        {
            app.Logger.LogInformation("{PlaybackMessage}", message);
            reportPlayback?.Invoke(message);
        });
        var roundController = new RoundController(playback);
        controller = roundController;
        app.MapPost(GsiPath, AcceptSnapshotAsync);
        app.Logger.LogInformation("Waiting for Counter-Strike 2 GSI at http://127.0.0.1:{Port}{Path}.", Port, GsiPath);
        return app;

        async Task<IResult> AcceptSnapshotAsync(HttpRequest request, CancellationToken cancellationToken)
        {
            if (request.Host.Host != "127.0.0.1")
                return Results.BadRequest();

            if (!request.HasJsonContentType())
                return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);

            if (request.ContentLength > MaxBodyBytes)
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

            await roundController.ApplyAsync(snapshot);
            return Results.NoContent();
        }
    }
}
