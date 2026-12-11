namespace Cs2MusicStop.Core;

public sealed class RoundController(SpotifyPlayback playback)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _enabled = true;
    private RoundPhase _phase;
    private bool _pauseHandled;
    private IMediaSession? _pausedSession;
    private long? _latestTimestamp;
    private long? _liveTimestamp;
    private long? _roundOverTimestamp;

    /// <returns>A diagnostic if disabling could not restore owned playback, otherwise null.</returns>
    public async Task<string?> SetEnabledAsync(bool enabled)
    {
        await _gate.WaitAsync();
        try
        {
            _enabled = enabled;
            return enabled ? null : await ResumeOwnedSessionAsync();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ApplyAsync(GameSnapshot snapshot)
    {
        await _gate.WaitAsync();
        try
        {
            if (snapshot.Timestamp < _latestTimestamp)
                return;

            // A same-second freeze-time update during live play may belong to the previous freeze time.
            if (_phase == RoundPhase.Live && snapshot.Phase == RoundPhase.FreezeTime
                && snapshot.Timestamp.HasValue && snapshot.Timestamp == _liveTimestamp)
            {
                return;
            }

            _latestTimestamp = snapshot.Timestamp ?? _latestTimestamp;

            if (snapshot.Phase is RoundPhase.FreezeTime or RoundPhase.Over)
            {
                if (snapshot.Phase == RoundPhase.Over && (_phase != RoundPhase.Over || snapshot.Timestamp.HasValue))
                    _roundOverTimestamp = snapshot.Timestamp;

                if (_phase != snapshot.Phase)
                {
                    _phase = snapshot.Phase;
                    _liveTimestamp = null;
                    _pauseHandled = false;
                    await ResumeOwnedSessionAsync();
                }
                return;
            }

            // Same-second or untimestamped live updates cannot prove a new round after over.
            if (_phase == RoundPhase.Over
                && (snapshot.Phase != RoundPhase.Live || !(snapshot.Timestamp > _roundOverTimestamp)))
                return;

            if (snapshot.Phase == RoundPhase.Live)
            {
                _phase = RoundPhase.Live;
                _liveTimestamp = snapshot.Timestamp ?? _liveTimestamp;
            }

            if (_phase != RoundPhase.Live)
                return;

            if (snapshot.Player is PlayerStatus.Dead or PlayerStatus.OtherPlayer)
            {
                _pauseHandled = true;
                await ResumeOwnedSessionAsync();
            }
            else if (_enabled && !_pauseHandled && snapshot is { Phase: RoundPhase.Live, Player: PlayerStatus.Alive })
            {
                _pauseHandled = true;
                _pausedSession = await playback.TryPauseAsync();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<string?> ResumeOwnedSessionAsync()
    {
        if (_pausedSession is not { } session)
            return null;

        _pausedSession = null;
        return await playback.ResumeAsync(session);
    }
}
