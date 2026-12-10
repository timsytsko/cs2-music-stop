# Architecture

- The Windows console app in `src/Cs2MusicStop` listens for GSI POSTs at `http://127.0.0.1:32123/gsi` via Kestrel. The matching CS2 configuration enables provider identity and timestamp, round phase, player ID, and player health.
- `GameSnapshot` in `src/Cs2MusicStop.Core` validates the fields the controller uses and reads current values from the top-level snapshot. Local health is interpreted only when the player and provider Steam IDs match. Missing fields are allowed and carry no evidence of player identity.
- `RoundController` serializes snapshots and playback operations. It takes one pause decision per round, including when its first usable snapshot arrives mid-round. Observed freeze time or a newer live snapshot after round end confirms the next round. GSI timestamps have one-second resolution. After a timestamped live update, a freeze-time snapshot with the same timestamp could still belong to the previous freeze time.
- `SpotifyPlayback` selects a unique, playing Spotify desktop session by its Windows source app ID. The Windows adapter wraps the WinRT media-session API. The controller remembers the exact session that accepted pause. It plays that session at the first qualifying event if the same session is still available and paused.
- The standalone test runner in `tests/Cs2MusicStop.Tests` exercises the parser, controller, and playback rules using simulated Windows media sessions. The HTTP smoke script runs against the Windows executable.

Round and playback ownership are held in memory. Recovery after an interrupted stream depends on the round evidence in later GSI snapshots. A play failure is logged once for that pause. Playback changes made in Spotify between GSI events are visible only through the session's current state.
