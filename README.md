# CS2 Music Stop

CS2 Music Stop pauses Spotify desktop when you're alive in a live Counter-Strike 2 round. It resumes the Windows media session it paused when you die, start spectating another player, or the round ends. Spotify can play during freeze time.

## Setup

1. Use Windows 11 or a Windows 10 release on build 19041 or newer that supports .NET 10. Install the .NET 10 SDK. The first build restores Microsoft's Windows SDK reference pack from NuGet. [Microsoft .NET requirements](https://learn.microsoft.com/dotnet/core/install/windows)
2. In Steam, open Counter-Strike 2's **Manage** menu and choose **Browse local files**. Copy [gamestate_integration_music_game_stop.cfg](gamestate_integration_music_game_stop.cfg) into `game/csgo/cfg`, then restart the game.
3. Open Spotify desktop and start a track. From this project's directory, run the utility:

   ```powershell
   dotnet run --project src/Cs2MusicStop -c Release
   ```

Keep the utility running in your Windows desktop session while you play. Press **Ctrl+C** to exit. If Spotify is paused when the utility exits or CS2 stops sending updates mid-round, you can resume it in Spotify.

## Build

Run this from the repository root:

```powershell
dotnet build src/Cs2MusicStop -c Release
```

The executable is written to `src/Cs2MusicStop/bin/Release/net10.0-windows10.0.19041.0/Cs2MusicStop.exe`.

## Verification

Build the Release configuration using the command above, then run:

```powershell
dotnet run --project tests/Cs2MusicStop.Tests -c Release
./tests/http-smoke.ps1
```

Stop any running instance of the utility before running the HTTP smoke test so TCP port 32123 is free. To check the game integration, play two consecutive rounds with music playing. Check that playback continues in freeze time, pauses when active play starts, and resumes on death or round end. The utility logs successful playback commands and failures.

The utility recognizes the Spotify Windows desktop installer and Microsoft Store media session IDs. Spotify must expose one Windows media session with a track playing when the utility first sees you alive in a live round.
