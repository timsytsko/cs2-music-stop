# CS2 MUSIC STOP

## Playback behavior

- Pause the selected music player when the CS2 round becomes live and the local player is alive. Music can keep playing during freeze time.
- Resume playback when the local player dies or the round ends, whichever comes first. Resume only playback that this utility paused.

## Desktop controls

- Start with automation enabled. The window and tray control and show the same state.
- Keep accepting game updates while disabled. Disabling automation attempts to resume the same Spotify session the utility paused, if it is still available and paused.
- After enabling automation, wait for a live update that identifies the local player as alive. A pause decision already made in that round remains in effect until the next round.
- Closing the window hides it to the tray. Open it again from the tray menu. The tray's **Exit** command disables automation and shuts down the listener.

## CS2 game state integration

Use Counter-Strike 2's built-in Game State Integration (GSI) to detect the round phase and local player state. Place a `gamestate_integration_music_game_stop.cfg` file in the game's `game/csgo/cfg` directory. Configure it to send JSON via HTTP POST to the utility's listener on `127.0.0.1`. Enable the `provider`, `round`, `player_id`, and `player_state` components.

- Use `round.phase == "live"` for the start of active play and `round.phase == "over"` for the end of the round.
- Use `player.state.health` only when `player.steamid` matches `provider.steamid`. The `player` object can refer to a teammate after the local player dies. If the reported player switches to a teammate after the utility paused music for the live round, resume playback even if the last update did not report zero health.

Send pause and resume commands to the music player through Windows media-session controls.
