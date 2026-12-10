namespace Cs2MusicStop.Core;

public enum PlaybackState { Other, Playing, Paused }

public interface IMediaSession
{
    string SourceId { get; }
    PlaybackState GetState();
    Task<bool> PauseAsync();
    Task<bool> PlayAsync();
}

public interface IMediaSessions
{
    Task<IReadOnlyList<IMediaSession>> GetSessionsAsync();
}

public sealed class SpotifyPlayback(IMediaSessions sessions, Action<string> log)
{
    internal async Task<IMediaSession?> TryPauseAsync()
    {
        try
        {
            var matches = (await sessions.GetSessionsAsync()).Where(IsSpotify).Take(2).ToArray();
            if (matches.Length != 1)
            {
                log(matches.Length == 0
                    ? "Windows did not report a Spotify desktop media session."
                    : "Windows reported more than one Spotify desktop media session.");
                return null;
            }

            var session = matches[0];
            if (session.GetState() != PlaybackState.Playing)
                return null;

            if (await session.PauseAsync())
            {
                log("Paused Spotify.");
                return session;
            }

            log("Spotify did not accept the pause command.");
        }
        catch (Exception error)
        {
            log($"Could not pause Spotify: {error.Message}");
        }

        return null;
    }

    internal async Task ResumeAsync(IMediaSession session)
    {
        try
        {
            if (!(await sessions.GetSessionsAsync()).Contains(session))
            {
                log("The Spotify media session that was paused is no longer available.");
                return;
            }

            if (session.GetState() != PlaybackState.Paused)
                return;

            log(await session.PlayAsync() ? "Resumed Spotify." : "Spotify did not accept the play command.");
        }
        catch (Exception error)
        {
            log($"Could not resume Spotify: {error.Message}");
        }
    }

    private static bool IsSpotify(IMediaSession session) =>
        string.Equals(session.SourceId, "Spotify.exe", StringComparison.OrdinalIgnoreCase)
        || string.Equals(session.SourceId, "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", StringComparison.OrdinalIgnoreCase);
}
