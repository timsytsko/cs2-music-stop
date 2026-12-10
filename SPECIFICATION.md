# CS2 MUSIC STOP

## Playback behavior

- Pause the selected music player when the CS2 round becomes live and the local player is alive. Music can keep playing during freeze time.
- Resume playback when the local player dies or the round ends, whichever comes first. Resume only playback that this utility paused.

## CS2 game state integration

Use Counter-Strike 2's built-in Game State Integration (GSI) to detect the round phase and local player state. Place a `gamestate_integration_music_game_stop.cfg` file in the game's `game/csgo/cfg` directory. Configure it to send JSON via HTTP POST to the utility's listener on `127.0.0.1`. Enable the `provider`, `round`, `player_id`, and `player_state` components.

- Use `round.phase == "live"` for the start of active play and `round.phase == "over"` for the end of the round.
- Use `player.state.health` only when `player.steamid` matches `provider.steamid`. The `player` object can refer to a teammate after the local player dies. If the reported player switches to a teammate after the utility paused music for the live round, resume playback even if the last update did not report zero health.

Send pause and resume commands to the music player through Windows media-session controls.
