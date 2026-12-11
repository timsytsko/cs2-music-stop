using System.Text.Json;
using Cs2MusicStop.Core;

const string desktopId = "Spotify.exe";
const string storeId = "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify";
const string browserId = "Chrome";

var cases = new (string Name, Func<Task> Run)[]
{
    ("Parses GSI's top-level current values, ignoring delta data", () => Run(() =>
    {
        Equal(new GameSnapshot(RoundPhase.Live, PlayerStatus.Alive), Parse("""
            {
                "provider": { "steamid": "76561198000000000" },
                "round": { "phase": "live" },
                "player": { "steamid": "76561198000000000", "state": { "health": 12 } },
                "previously": { "round": { "phase": "freezetime" }, "player": { "state": { "health": 0 } } }
            }
            """));
    })),
    ("Distinguishes missing identity from an identified spectated player", () => Run(() =>
    {
        Equal(new GameSnapshot(RoundPhase.Live, PlayerStatus.Unknown), Parse("""
            { "round": { "phase": "live" }, "player": { "steamid": "76561198000000001", "state": { "health": 0 } } }
            """));
        Equal(new GameSnapshot(RoundPhase.Live, PlayerStatus.OtherPlayer), Parse("""
            {
                "provider": { "steamid": "76561198000000000" },
                "round": { "phase": "live" },
                "player": { "steamid": "76561198000000001", "state": { "health": 100 } }
            }
            """));
    })),
    ("Parses a round end without identity and an identity without phase", () => Run(() =>
    {
        Equal(new GameSnapshot(RoundPhase.Over, PlayerStatus.Unknown), Parse("""{ "round": { "phase": "over" } }"""));
        Equal(new GameSnapshot(RoundPhase.Unknown, PlayerStatus.Dead), Parse("""
            {
                "provider": { "steamid": "76561198000000000" },
                "player": { "steamid": "76561198000000000", "state": { "health": 0 } }
            }
            """));
    })),
    ("Rejects malformed shapes and ambiguous fields", () => Run(() =>
    {
        foreach (var json in new[]
        {
            "[]",
            """{ "round": [] }""",
            """{ "round": { "phase": 1 } }""",
            """{ "round": { "phase": "over", "phase": "live" } }""",
            """{ "provider": { "steamid": 42 } }""",
            """{ "provider": { "steamid": "not-an-id" } }""",
            """{ "player": { "state": { "health": -1 } } }""",
            """{ "player": { "state": { "health": "100" } } }"""
        })
        {
            using var document = JsonDocument.Parse(json);
            Equal(false, GameSnapshot.TryParse(document.RootElement, out _));
        }
    })),
    ("Rejects undecodable UTF-16 escapes in consumed GSI strings", () => Run(() =>
    {
        foreach (var json in new[]
        {
            """{ "round": { "phase": "\ud800" } }""",
            """{ "provider": { "steamid": "\ud800" } }"""
        })
        {
            using var document = JsonDocument.Parse(json);
            Equal(false, GameSnapshot.TryParse(document.RootElement, out _));
        }
    })),
    ("Rejects undecodable UTF-16 escapes in inspected GSI property names", () => Run(() =>
    {
        using var document = JsonDocument.Parse("""{ "round": { "p\ud800": "live" } }""");
        Equal(false, GameSnapshot.TryParse(document.RootElement, out _));
    })),
    ("Freezetime leaves playback alone and duplicate live and death updates are idempotent", async () =>
    {
        var spotify = new FakeSession(desktopId);
        var (controller, _) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.FreezeTime, PlayerStatus.Alive));
        Equal(PlaybackState.Playing, spotify.State);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        Equal(PlaybackState.Paused, spotify.State);
        await controller.ApplyAsync(new(RoundPhase.Unknown, PlayerStatus.Dead));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Dead));
        Equal(PlaybackState.Playing, spotify.State);
        Equal(1, spotify.PauseRequests);
        Equal(1, spotify.PlayRequests);
    }),
    ("First snapshot mid-round is enough and missing identity does not resume", async () =>
    {
        var spotify = new FakeSession(storeId);
        var browser = new FakeSession(browserId);
        var (controller, _) = Setup(browser, spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Unknown));
        Equal(PlaybackState.Paused, spotify.State);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.OtherPlayer));
        await controller.ApplyAsync(new(RoundPhase.Over, PlayerStatus.Unknown));
        Equal(1, spotify.PlayRequests);
        Equal(0, browser.PauseRequests);
        Equal(0, browser.PlayRequests);
    }),
    ("An incomplete live snapshot can be followed by the first identified living player", async () =>
    {
        var spotify = new FakeSession(desktopId);
        var (controller, _) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Unknown));
        Equal(0, spotify.PauseRequests);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        Equal(1, spotify.PauseRequests);
    }),
    ("A round ends independently of identity and the next freezetime opens another round", async () =>
    {
        var spotify = new FakeSession(desktopId);
        var (controller, _) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        await controller.ApplyAsync(new(RoundPhase.Over, PlayerStatus.Unknown));
        await controller.ApplyAsync(new(RoundPhase.Over, PlayerStatus.Unknown));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        Equal(PlaybackState.Playing, spotify.State);
        Equal(1, spotify.PauseRequests);
        await controller.ApplyAsync(new(RoundPhase.FreezeTime, PlayerStatus.Unknown));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        Equal(PlaybackState.Paused, spotify.State);
        Equal(2, spotify.PauseRequests);
    }),
    ("A confirmed following freezetime ends a round if its over snapshot was missed", async () =>
    {
        var spotify = new FakeSession(desktopId);
        var (controller, _) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        await controller.ApplyAsync(new(RoundPhase.FreezeTime, PlayerStatus.Unknown));
        Equal(PlaybackState.Playing, spotify.State);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        Equal(2, spotify.PauseRequests);
    }),
    ("Same-second delayed freezetime cannot rearm a live round, but a newer one can", async () =>
    {
        var spotify = new FakeSession(storeId);
        var (controller, _) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.FreezeTime, PlayerStatus.Alive, 120));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 120));
        await controller.ApplyAsync(new(RoundPhase.FreezeTime, PlayerStatus.Alive, 120));
        Equal(PlaybackState.Paused, spotify.State);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 120));
        Equal(1, spotify.PauseRequests);
        await controller.ApplyAsync(new(RoundPhase.FreezeTime, PlayerStatus.Alive, 121));
        Equal(PlaybackState.Playing, spotify.State);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 122));
        Equal(2, spotify.PauseRequests);
    }),
    ("An incomplete snapshot at the next freezetime does not prevent rearm", async () =>
    {
        var spotify = new FakeSession(storeId);
        var (controller, _) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 120));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Dead, 121));
        await controller.ApplyAsync(new(RoundPhase.Unknown, PlayerStatus.Unknown, 130));
        await controller.ApplyAsync(new(RoundPhase.FreezeTime, PlayerStatus.Alive, 130));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 145));
        Equal(PlaybackState.Paused, spotify.State);
        Equal(2, spotify.PauseRequests);
    }),
    ("Freezetime in the same second as over is an explicit new-round boundary", async () =>
    {
        var spotify = new FakeSession(storeId);
        var (controller, _) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 120));
        await controller.ApplyAsync(new(RoundPhase.Over, PlayerStatus.Unknown, 121));
        await controller.ApplyAsync(new(RoundPhase.FreezeTime, PlayerStatus.Alive, 121));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 121));
        Equal(PlaybackState.Paused, spotify.State);
        Equal(2, spotify.PauseRequests);
    }),
    ("Parses GSI provider timestamps as optional whole seconds", () => Run(() =>
    {
        Equal(new GameSnapshot(RoundPhase.Over, PlayerStatus.Unknown, 1784141151), Parse("""
            { "provider": { "timestamp": 1784141151 }, "round": { "phase": "over" } }
            """));
    })),
    ("Strictly newer live timestamps rearm when freezetime was missed", async () =>
    {
        var spotify = new FakeSession(storeId);
        var (controller, _) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 120));
        await controller.ApplyAsync(new(RoundPhase.Over, PlayerStatus.Unknown, 121));
        await controller.ApplyAsync(new(RoundPhase.Over, PlayerStatus.Unknown, 121));
        await controller.ApplyAsync(new(RoundPhase.FreezeTime, PlayerStatus.Unknown, 119));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 121));
        Equal(PlaybackState.Playing, spotify.State);
        Equal(1, spotify.PauseRequests);
        await controller.ApplyAsync(new(RoundPhase.Unknown, PlayerStatus.Unknown, 122));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 122));
        await controller.ApplyAsync(new(RoundPhase.Over, PlayerStatus.Unknown, 121));
        Equal(PlaybackState.Paused, spotify.State);
        Equal(2, spotify.PauseRequests);
    }),
    ("A death reported first rules out pause in that round", async () =>
    {
        var spotify = new FakeSession(desktopId);
        var (controller, _) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Dead));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        Equal(0, spotify.PauseRequests);
    }),
    ("Already-paused Spotify never receives play", async () =>
    {
        var spotify = new FakeSession(desktopId) { State = PlaybackState.Paused };
        var (controller, _) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        await controller.ApplyAsync(new(RoundPhase.Over, PlayerStatus.Unknown));
        Equal(0, spotify.PauseRequests);
        Equal(0, spotify.PlayRequests);
    }),
    ("Missing and ambiguous matches leave all sessions untouched", async () =>
    {
        var browser = new FakeSession(browserId);
        var similarName = new FakeSession("FakeSpotify.exe");
        var firstSpotify = new FakeSession(desktopId);
        var secondSpotify = new FakeSession(storeId) { State = PlaybackState.Paused };
        foreach (var sessions in new FakeSession[][] { [browser, similarName], [browser, firstSpotify, secondSpotify] })
        {
            var (controller, _) = Setup(sessions);
            await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
            await controller.ApplyAsync(new(RoundPhase.Over, PlayerStatus.Unknown));
            foreach (var session in sessions)
            {
                Equal(0, session.PauseRequests);
                Equal(0, session.PlayRequests);
            }
        }
    }),
    ("Replacing Spotify with a new session using the same source ID cannot transfer play", async () =>
    {
        var spotify = new FakeSession(desktopId);
        var replacement = new FakeSession(desktopId) { State = PlaybackState.Paused };
        var (controller, source) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        source.Sessions = [replacement];
        await controller.ApplyAsync(new(RoundPhase.Over, PlayerStatus.Unknown));
        Equal(0, spotify.PlayRequests);
        Equal(0, replacement.PlayRequests);
    }),
    ("If the original session is already playing, no play command is needed", async () =>
    {
        var spotify = new FakeSession(desktopId);
        var (controller, _) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        spotify.State = PlaybackState.Playing;
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Dead));
        Equal(0, spotify.PlayRequests);
    }),
    ("A rejected or throwing pause never earns ownership or retries during the same round", async () =>
    {
        foreach (var command in new Func<Task<bool>>[]
        {
            () => Task.FromResult(false),
            () => Task.FromException<bool>(new InvalidOperationException("Simulated pause failure"))
        })
        {
            var spotify = new FakeSession(desktopId) { PauseCommand = command };
            var (controller, _) = Setup(spotify);
            await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
            await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
            await controller.ApplyAsync(new(RoundPhase.Over, PlayerStatus.Unknown));
            Equal(PlaybackState.Playing, spotify.State);
            Equal(1, spotify.PauseRequests);
            Equal(0, spotify.PlayRequests);
        }
    }),
    ("A rejected or throwing play is attempted once", async () =>
    {
        foreach (var command in new Func<Task<bool>>[]
        {
            () => Task.FromResult(false),
            () => Task.FromException<bool>(new InvalidOperationException("Simulated play failure"))
        })
        {
            var spotify = new FakeSession(desktopId) { PlayCommand = command };
            var (controller, _) = Setup(spotify);
            await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
            await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Dead));
            await controller.ApplyAsync(new(RoundPhase.Over, PlayerStatus.Unknown));
            Equal(PlaybackState.Paused, spotify.State);
            Equal(1, spotify.PlayRequests);
        }
    }),
    ("Disabling resumes the owned session once and preserves the round's pause decision", async () =>
    {
        var spotify = new FakeSession(desktopId);
        var (controller, _) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 120));
        Equal<string?>(null, await controller.SetEnabledAsync(false));
        Equal<string?>(null, await controller.SetEnabledAsync(false));
        Equal(PlaybackState.Playing, spotify.State);
        Equal(1, spotify.PlayRequests);

        await controller.SetEnabledAsync(true);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 121));
        Equal(1, spotify.PauseRequests);
        await controller.ApplyAsync(new(RoundPhase.FreezeTime, PlayerStatus.Alive, 122));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 123));
        Equal(2, spotify.PauseRequests);
    }),
    ("Re-enabling waits for an eligible live snapshot and ignores stale snapshots", async () =>
    {
        var spotify = new FakeSession(desktopId);
        var (controller, _) = Setup(spotify);
        await controller.SetEnabledAsync(false);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 120));
        await controller.SetEnabledAsync(true);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 119));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Unknown, 121));
        Equal(0, spotify.PauseRequests);

        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 122));
        Equal(1, spotify.PauseRequests);
    }),
    ("A death seen while disabled rules out pause in that round", async () =>
    {
        var spotify = new FakeSession(desktopId);
        var (controller, _) = Setup(spotify);
        await controller.SetEnabledAsync(false);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Dead, 120));
        await controller.SetEnabledAsync(true);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 121));
        Equal(0, spotify.PauseRequests);
    }),
    ("Disabling leaves manually paused and replacement sessions paused", async () =>
    {
        var spotify = new FakeSession(desktopId) { State = PlaybackState.Paused };
        var (controller, source) = Setup(spotify);
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 120));
        Equal<string?>(null, await controller.SetEnabledAsync(false));
        Equal(0, spotify.PlayRequests);

        spotify.State = PlaybackState.Playing;
        await controller.SetEnabledAsync(true);
        await controller.ApplyAsync(new(RoundPhase.FreezeTime, PlayerStatus.Alive, 121));
        await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive, 122));
        Equal(PlaybackState.Paused, spotify.State);

        var replacement = new FakeSession(desktopId) { State = PlaybackState.Paused };
        source.Sessions = [replacement];
        await controller.SetEnabledAsync(false);
        Equal(0, spotify.PlayRequests);
        Equal(0, replacement.PlayRequests);
    }),
    ("A failed resume reports its diagnostic and leaves automation disabled", async () =>
    {
        foreach (var command in new Func<Task<bool>>[]
        {
            () => Task.FromResult(false),
            () => Task.FromException<bool>(new InvalidOperationException("Simulated play failure"))
        })
        {
            var spotify = new FakeSession(desktopId) { PlayCommand = command };
            var messages = new List<string>();
            var sessions = new FakeSessions { Sessions = [spotify] };
            var controller = new RoundController(new SpotifyPlayback(sessions, messages.Add));
            await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
            messages.Clear();
            var diagnostic = await controller.SetEnabledAsync(false);
            Equal(true, !string.IsNullOrWhiteSpace(diagnostic));
            Equal(diagnostic, messages.Single());
            Equal<string?>(null, await controller.SetEnabledAsync(false));
            Equal(PlaybackState.Paused, spotify.State);
            Equal(1, spotify.PlayRequests);

            spotify.State = PlaybackState.Playing;
            await controller.ApplyAsync(new(RoundPhase.FreezeTime, PlayerStatus.Alive));
            await controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
            Equal(1, spotify.PauseRequests);
        }
    }),
    ("Disable waits for the outstanding pause and then restores playback", async () =>
    {
        var paused = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var spotify = new FakeSession(desktopId) { PauseCommand = () => paused.Task };
        var (controller, _) = Setup(spotify);
        var live = controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        var disable = controller.SetEnabledAsync(false);
        Equal(false, disable.IsCompleted);
        Equal(0, spotify.PlayRequests);

        paused.SetResult(true);
        await Task.WhenAll(live, disable).WaitAsync(TimeSpan.FromSeconds(5));
        Equal(PlaybackState.Playing, spotify.State);
        Equal(1, spotify.PauseRequests);
        Equal(1, spotify.PlayRequests);
    }),
    ("An overlapping death waits for the outstanding pause operation", async () =>
    {
        var paused = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var spotify = new FakeSession(desktopId) { PauseCommand = () => paused.Task };
        var (controller, _) = Setup(spotify);
        var live = controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Alive));
        var dead = controller.ApplyAsync(new(RoundPhase.Live, PlayerStatus.Dead));
        Equal(0, spotify.PlayRequests);
        Equal(false, dead.IsCompleted);
        paused.SetResult(true);
        await Task.WhenAll(live, dead).WaitAsync(TimeSpan.FromSeconds(5));
        Equal(PlaybackState.Playing, spotify.State);
        Equal(1, spotify.PauseRequests);
        Equal(1, spotify.PlayRequests);
    })
};

int failures = 0;
foreach (var (name, run) in cases)
{
    try
    {
        await run();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception error)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {name}: {error.Message}");
    }
}

Console.WriteLine($"{cases.Length - failures}/{cases.Length} passed.");
return failures == 0 ? 0 : 1;

static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"Expected {expected}, got {actual}");
}

static Task Run(Action action)
{
    action();
    return Task.CompletedTask;
}

static GameSnapshot Parse(string json)
{
    using var document = JsonDocument.Parse(json);
    if (!GameSnapshot.TryParse(document.RootElement, out var snapshot))
        throw new InvalidOperationException("The GSI snapshot was rejected.");
    return snapshot;
}

static (RoundController Controller, FakeSessions Source) Setup(params FakeSession[] sessions)
{
    var source = new FakeSessions { Sessions = sessions };
    return (new RoundController(new SpotifyPlayback(source, _ => { })), source);
}

sealed class FakeSessions : IMediaSessions
{
    public required IReadOnlyList<IMediaSession> Sessions { get; set; }

    public Task<IReadOnlyList<IMediaSession>> GetSessionsAsync() => Task.FromResult(Sessions);
}

sealed class FakeSession(string sourceId) : IMediaSession
{
    public string SourceId { get; } = sourceId;
    public PlaybackState State { get; set; } = PlaybackState.Playing;
    public int PauseRequests { get; private set; }
    public int PlayRequests { get; private set; }
    public Func<Task<bool>> PauseCommand { get; init; } = () => Task.FromResult(true);
    public Func<Task<bool>> PlayCommand { get; init; } = () => Task.FromResult(true);

    public PlaybackState GetState() => State;

    public async Task<bool> PauseAsync()
    {
        PauseRequests++;
        bool succeeded = await PauseCommand();
        if (succeeded)
            State = PlaybackState.Paused;
        return succeeded;
    }

    public async Task<bool> PlayAsync()
    {
        PlayRequests++;
        bool succeeded = await PlayCommand();
        if (succeeded)
            State = PlaybackState.Playing;
        return succeeded;
    }
}
