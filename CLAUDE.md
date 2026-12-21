# OctoShoots / Ink Deep: working rules

Godot 4 .NET (C#). The deterministic sim lives in `src/Core` (tested with xUnit in `src/Core.Tests`), presentation in
`src/Game`, shaders in `assets/shaders`. Design docs are in `docs/`: **GAME.md is the one current design** and lists
the system documents; THEME-BIBLE.md is the guideline. `docs/proposals/` holds ideas not built, `docs/archive/`
superseded designs (history only, never rules).

## Art direction (standing rules)

- **Creatures look real, not cartoonish.** No goofy eyes, faces, brows, crowns or other cartoon features on
  creatures or bosses. Model them on the real animal (a clam is a real clam: heavy ribbed valves that open and
  close; a slug is a slug). Their behaviour should read from their body: a shell opening, a body creeping, ink
  dripping.
- **Two forces, two looks.** Light is Clementine's: warm gold to white, bright and alive. Corruption is ink: black,
  glossy, light-drinking, and it drains colour out of the world (grey, ashen) rather than painting it. Anything that
  belongs to the corruption (its creatures' bodies, their projectiles, meters, stains) uses the ink look. Anything
  that cleanses uses light. Beyond that, any colour is allowed: accents, UI colours and tints of her light are free to
  use where they help.
- **Clementine stays the warm light in the scene.** Nothing else should out-glow her except a moment of cleansing
  (a burst, a freed creature).
- **No boss cut-in, no faces in play.** Bosses are met in their arena alone.
- **Creatures do not "see" in a cartoon way.** Bosses and mobs act from what they are (a clam throws from its
  opening and does not turn to face her); avoid behaviour that implies a face tracking her.

## Bosses (standing rules)

- **The Hollow Moon (depth 11) is the one boss.** Depths 1–10 have no bosses since 0.358.0: elite Murklings take
  their place (GAME.md §6 Elites). The rules below hold for any boss.
- **Every boss holds a corrupted pearl.** It is what makes the boss attack and "be evil". Beating a boss is always a
  matter of finding that pearl and illuminating it with her light: it is the boss's only weak spot
  (`PlaneBoss.PearlAt`), possibly reachable only at certain moments (Queen Clam: while her shell is open).
- **On defeat the pearl is cleansed** (it bursts with light and turns white, washing the arena clean) and **becomes
  the reward**: a pearl to collect, left at the exact place it was attached to the boss (`Placed`, no fall). The
  boss moves away from under it.
- The boss's own projectiles are corruption (ink) and cannot be cleared by her light; no other creature is inside
  the arena during the fight.

## Workflow

- Run `dotnet build OctoShoots.csproj` and `dotnet test src/Core.Tests` before committing.
- Bump `src/Game/GameVersion.cs` with each user-visible change and keep the docs in `docs/` in step with the code:
  GAME.md and the system document the change touches. Never write rules into `docs/archive/`.
