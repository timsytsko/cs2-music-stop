using Cs2MusicStop.Core;
using Windows.Media.Control;
using NativeSession = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using NativeStatus = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Cs2MusicStop;

internal sealed class WindowsMediaSessions : IMediaSessions
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;

    public async Task<IReadOnlyList<IMediaSession>> GetSessionsAsync()
    {
        _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        return _manager.GetSessions().Select(session => new WindowsMediaSession(session)).ToArray();
    }

    // Record equality uses the Windows session's projected identity across enumerations.
    private sealed record WindowsMediaSession(NativeSession Native) : IMediaSession
    {
        public string SourceId => Native.SourceAppUserModelId;

        public PlaybackState GetState() => Native.GetPlaybackInfo().PlaybackStatus switch
        {
            NativeStatus.Playing => PlaybackState.Playing,
            NativeStatus.Paused => PlaybackState.Paused,
            _ => PlaybackState.Other
        };

        public async Task<bool> PauseAsync() => await Native.TryPauseAsync();

        public async Task<bool> PlayAsync() => await Native.TryPlayAsync();
    }
}
