# Lever Rifle: where sounds and effects go

Made by `ArtSource/Tools/build_leverrifle.py` (edit CUES there). Each line is also a marker on the timeline in `LeverRifle.blend` (60 frames = 1 second, the game's own speed; it loads 3 rounds here, up to 8 in the game).

| Frame | Kind | What | When in the game | Status |
|---|---|---|---|---|
| 31 | VFX | Muzzle flash + smoke | the shot | in game (basic): improve in the VFX pass |
| 31 | SFX | Gunshot | the shot | stand-in: needs `gunshot` |
| 37 | SFX | Lever down: bolt slides back, hammer cocks | 0.1 s after the shot | stand-in: one clack at 0.19 s |
| 42 | VFX | Spent case flies out of the top, a wisp of smoke with it | 0.19 s after the shot | case in game; the wisp is missing |
| 53 | SFX | Lever up: bolt shuts | 0.36 s after the shot | missing |
| 76 | SFX | Case tinkles on the deck | about 0.75 s after the shot | missing |
| 91 | SFX | Rolled over to its gate (cloth, a hand on wood) | reload starts | missing |
| 136 | SFX | Round 1 pushed through the gate, which springs shut | 0.45 s into each round | stand-in: needs `shell_in` |
| 166 | SFX | Round 2 pushed through the gate, which springs shut | 0.45 s into each round | stand-in: needs `shell_in` |
| 196 | SFX | Round 3 pushed through the gate, which springs shut | 0.45 s into each round | stand-in: needs `shell_in` |
| 205 | SFX | Lever worked (only if it was empty) | 0.1 s into closing | stand-in: plays 0.1 s early |

## Pull-out and inspect (F)

Markers on the timeline in `LeverRifle_Inspect.blend` (`ArtSource/Tools/preview_inspect.py`): pulled out, hammer cocked, hands
shift, rolled over, lever down, lever up. The lever's two use the open / shut stand-ins in the game; the rest are missing.
