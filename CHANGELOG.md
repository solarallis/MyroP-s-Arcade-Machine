# Changelog

## Arcade modernization

- HeliCave now runs flight, wall travel, and scoring on Unity's fixed timestep. The tuning uses the original 60 FPS values.
- Melon spectators interpolate between snapshots using stable fruit IDs. Merge, finish, and reset snapshots reconcile the displayed fruit set. Returning spectators rebuild the latest received state.
- Top scores use separate entries for separate runs, including equal scores. Score submissions identify the active cabinet owner through VRChat's network caller API. Scoreboard ownership stays with its existing owner during submissions, and rankings remain synchronized for late joiners.
- Cabinets create independent screen render textures by default. Each cabinet can override its resolution or keep direct rendering into an assigned asset.
- Proximity disables idle rendering. A local game can finish while its player is outside the trigger. HeliCave defers spawning its pawn and walls until needed, and Melon reuses snapshot arrays while the fruit count stays constant.
- A scoreboard can display persistent personal bests for one game using VRChat PlayerData. This is optional and defaults to instance scoring.
- The Unity editor includes a scene validator for missing cabinet references, shared scoreboards, and render configurations.

See [installation and migration](README.md) and the [audit and validation procedure](Doc/ModernizationAudit.md).
