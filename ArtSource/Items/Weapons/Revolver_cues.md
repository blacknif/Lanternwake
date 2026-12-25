# Revolver: where sounds and effects go

Made by `ArtSource/Tools/build_revolver.py` (edit CUES there). Each line is also a marker on the timeline in `Revolver.blend` (60 frames = 1 second, the game's own speed).

| Frame | Kind | What | When in the game | Status |
|---|---|---|---|---|
| 31 | VFX | Muzzle flash + smoke | the shot | in game (basic): improve in the VFX pass |
| 31 | SFX | Gunshot | the shot | stand-in: needs `gunshot` |
| 36 | SFX | Cylinder clicks round | 0.08 s after the shot | missing |
| 52 | SFX | Hammer cocked | 0.35 s after the shot | missing |
| 79 | SFX | Latch opens | reload starts | stand-in: needs `shotgun_open` (shared with the shotgun) |
| 102 | VFX | Six cases thrown out | 0.38 s into opening | in game; a puff of smoke from the chambers could be added |
| 129 | SFX | Cases tinkle on the deck | about 0.45 s after they're thrown | missing |
| 123 | SFX | Round 1 pushed in | 0.29 s into each round | stand-in: needs `shell_in` |
| 142 | SFX | Round 2 pushed in | 0.29 s into each round | stand-in: needs `shell_in` |
| 162 | SFX | Round 3 pushed in | 0.29 s into each round | stand-in: needs `shell_in` |
| 181 | SFX | Round 4 pushed in | 0.29 s into each round | stand-in: needs `shell_in` |
| 200 | SFX | Round 5 pushed in | 0.29 s into each round | stand-in: needs `shell_in` |
| 219 | SFX | Round 6 pushed in | 0.29 s into each round | stand-in: needs `shell_in` |
| 234 | SFX | Snaps shut | 0.22 s into closing | stand-in: needs `shotgun_close`. Plays 0.22 s too early now (as closing starts) |
| 234 | VFX | Tiny spark / glint at the latch | 0.22 s into closing | missing (optional) |
| 255 | SFX | Hammer cocked | just after the reload | missing |

Not on this timeline: a dry click when you fire empty (SFX, missing); the bullet landing (VFX + SFX, in game; `impact_*` files still stand-ins).

## Pull-out and inspect (F)

Markers on the timeline in `Revolver_Inspect.blend` (`ArtSource/Tools/preview_inspect.py`).

| Frame | Kind | What | When in the game | Status |
|---|---|---|---|---|
| 4 | SFX | Pulled out (cloth / leather) | as it comes out | missing |
| 27 | SFX | Hammer cocked | 0.44 s after it comes out | missing |
| 70 | SFX | Hand shifts | inspect starts | missing |
| 133 | SFX | Rolled over | 1.1 s in | missing |
| 220 | SFX | Breaks open | 2.55 s in | stand-in: needs `shotgun_open` |
| 232 | SFX | Cylinder spins | 2.75 s in | missing |
| 284 | SFX | Snaps shut | 3.6 s in | stand-in: needs `shotgun_close` |
| 284 | VFX | Glint at the latch | 3.6 s in | missing (optional) |
