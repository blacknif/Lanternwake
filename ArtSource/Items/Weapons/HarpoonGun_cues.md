# HarpoonGun: where sounds and effects go

Written by its build script in `ArtSource/Tools` (edit CUES there). Each line is also a marker on the timeline in `HarpoonGun.blend` (60 frames = 1 second, the game's own speed).

| Frame | Kind | What | When in the game | Status |
|---|---|---|---|---|
| 31 | SFX | Dull thump of the charge, the hammer's snap in front of it | the shot | in game: `harpoon_fire` |
| 31 | VFX | Muzzle flash + a soft puff of black-powder smoke | the shot | missing (a gun's flash is only for bullets) |
| 33 | SFX | Line whipping off the reel, the reel whirring | while it flies out | missing |
| 55 | SFX | Harpoon strikes wood, rock or flesh | when it lands | in game (the weapon's hit sound) |
| 55 | VFX | Splash or chips where it lands | when it lands | missing for the harpoon |
| 58 | SFX | Rope snaps taut | hooked or stuck | missing |
| 91 | SFX | Reel winding in: quick ratchet clicks | all the way back (and while you hold left mouse on a hooked one) | missing |
| 124 | SFX | Harpoon knocks home in the muzzle | ready again | missing |
| 149 | SFX | Hammer cocked | just after | missing |

Not on this timeline: letting a hooked one go (SFX, missing). **The pull-out and inspect are a proposal**: `WeaponShow.cs` has none for the Harpoon Gun yet. Both hands stay on it, and the muzzle never turns right.

## Pull-out and inspect (F)

Markers on the timeline in `HarpoonGun_Inspect.blend` (`preview_inspect.py`).

| Frame | Kind | What | When in the game | Status |
|---|---|---|---|---|
| 4 | SFX | Pulled out (cloth, a hand on wood) | as it comes out | missing |
| 27 | SFX | Hammer cocked | 0.44 s after it comes out | missing |
| 70 | SFX | Hands shift | inspect starts | missing |
| 169 | SFX | Reel thumbed round against its spring: 3 ratchet clicks | 1.7 s in | missing |
| 199 | SFX | Reel springs back tight | 2.2 s in | missing |
