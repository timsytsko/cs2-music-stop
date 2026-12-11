# CS2 Music Stop

CS2 Music Stop pauses Spotify desktop when you're alive in a live Counter-Strike 2 round. It resumes the Windows media session it paused when you die, start spectating another player, or the round ends. Spotify can play during freeze time.

## Setup

1. Use Windows 11 or a Windows 10 release on build 19041 or newer that supports .NET 10. Install the .NET 10 SDK. The first build restores Microsoft's Windows SDK reference pack from NuGet. [Microsoft .NET requirements](https://learn.microsoft.com/dotnet/core/install/windows)
2. In Steam, open Counter-Strike 2's **Manage** menu and choose **Browse local files**. Copy [gamestate_integration_music_game_stop.cfg](gamestate_integration_music_game_stop.cfg) into `game/csgo/cfg`, then restart the game.
3. Open Spotify desktop and start a track. From this project's directory, run the utility:

   ```powershell
   dotnet run --project src/Cs2MusicStop -c Release
   ```

Automation starts enabled each time you launch the utility. Use **Disable** to stop automatic pauses and attempt to resume Spotify if the utility paused it. The game listener stays connected. Use **Enable** to resume automation on the next eligible update. If the utility already made its pause decision for the current round, it waits for the next round.

Closing the window hides it in the Windows notification area. Right-click the tray icon to open the window, change the automation state, or exit. **Exit** attempts to resume Spotify if the utility paused it, then shuts down the listener. If the utility is forcibly stopped or CS2 stops sending updates mid-round, you can resume playback in Spotify.

## Build

Run this from the repository root:

```powershell
dotnet build src/Cs2MusicStop -c Release
```

The executable is written to `src/Cs2MusicStop/bin/Release/net10.0-windows10.0.19041.0/Cs2MusicStop.exe`.

To run in a terminal after building, use the .NET entry DLL. Press **Ctrl+C** to exit headless mode.

```powershell
dotnet ./src/Cs2MusicStop/bin/Release/net10.0-windows10.0.19041.0/Cs2MusicStop.dll --headless
```

## Verification

Build the Release configuration using the command above, then run:

```powershell
dotnet run --project tests/Cs2MusicStop.Tests -c Release
./tests/http-smoke.ps1
```

Stop any running instance of the utility before running the HTTP smoke test so TCP port 32123 is free. To check the game integration, play two consecutive rounds with music playing. Check that playback continues in freeze time, pauses when active play starts, and resumes on death or round end.

To check the desktop controls, close the window and reopen it from the tray. Toggle automation in both places and verify that the displayed state agrees. During a live round after the utility pauses Spotify, use **Disable** or **Exit** and check that Spotify resumes. The window shows the latest playback message, and headless mode prints playback messages to the terminal.

The utility recognizes the Spotify Windows desktop installer and Microsoft Store media session IDs. Spotify must expose one Windows media session with a track playing when the utility first sees you alive in a live round.
