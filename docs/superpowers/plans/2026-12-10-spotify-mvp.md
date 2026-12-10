# Spotify MVP Implementation Plan

> Implement the approved Windows console utility using the project's developer and independent-review workflow.

**Goal** — Pause Spotify during active CS2 play and resume only the session the utility paused.

**Architecture** — A loopback HTTP endpoint passes validated GSI snapshots to a serialized round controller. The controller uses a Windows media-session adapter, which detects Spotify automatically.

**Tech stack** — C#, .NET 10, Windows media controls, and built-in .NET libraries and frameworks.

**Spec** — [SPECIFICATION.md](../../../SPECIFICATION.md) and the approved choice of Spotify desktop on Windows.

## Constraints

- Listen on IPv4 loopback only. Keep the listener URI and the supplied GSI file in sync.
- Pause only a unique Spotify session that is playing. Use explicit pause and play commands. Hold the original session for resume.
- Validate local health against both Steam IDs. Preserve the desktop Spotify scope and use no third-party packages.

## Implementation and verification

- [x] Check .NET Windows targeting and Windows media-session access on the host. Check whether Spotify and CS2 are available for the live smoke test.
- [x] Create focused automated tests for GSI parsing and the round sequence, including incomplete updates and malformed JSON, duplicate live and death updates, a teammate switch, round end without player data, and consecutive rounds.
- [x] Implement GSI snapshot parsing and the round controller. Allow freeze time, require an identified living local player for pause, and resume the owned session at the first qualifying event. Serialize processing so overlapping requests cannot duplicate commands.
- [x] Cover Spotify selection and ownership with fake media sessions. Test an already-paused player, an absent or ambiguous match, failed commands, and a session replacement. Implement the WinRT adapter and retain the exact session that received a successful pause.
- [x] Wire up the executable endpoint and `gamestate_integration_music_game_stop.cfg`. Exercise the endpoint with local HTTP requests to confirm routing and JSON handling.
- [x] Add setup and verification instructions in `README.md` and module boundaries in `ARCHITECTURE.md`. Run the full automated checks and a Release build. Verify two consecutive local CS2 rounds with Spotify desktop when both applications are available.
- [x] Get an independent review and address findings.
- [ ] Get final approval under `AGENTS.md`.
