# CoachShotgun: where sounds and effects go

Written by its build script in `ArtSource/Tools` (edit CUES there). Each line is also a marker on the timeline in `CoachShotgun.blend` (60 frames = 1 second, the game's own speed).

| Frame | Kind | What | When in the game | Status |
|---|---|---|---|---|
| 31 | SFX | Blast | first shot | stand-in: needs `shotgun` |
| 31 | VFX | Muzzle flash + smoke (right barrel) | first shot | in game (basic): bigger than the Revolver's in the VFX pass |
| 61 | SFX | Blast | second shot | stand-in: needs `shotgun` |
| 61 | VFX | Muzzle flash + smoke (left barrel) | second shot | in game (basic): bigger than the Revolver's in the VFX pass |
| 103 | SFX | Breaks open | reload starts | stand-in: needs `shotgun_open` |
| 116 | VFX | Two spent shells thrown out | 0.21 s into opening | in game; a curl of smoke from the chambers could be added |
| 143 | SFX | Shells drop on the deck | about 0.45 s after they're thrown | missing |
| 154 | SFX | Shell 1 pushed in | 0.5 s into each shell | stand-in: needs `shell_in` |
| 187 | SFX | Shell 2 pushed in | 0.5 s into each shell | stand-in: needs `shell_in` |
| 199 | SFX | Snaps shut | 0.15 s into closing | stand-in: needs `shotgun_close`. Plays 0.15 s too early now (as closing starts) |
| 215 | SFX | Hammers cocked | just after the reload | missing |

Not on this timeline: a dry click when you fire empty (SFX, missing); the pellets landing (VFX + SFX, in game; `impact_*` files still stand-ins).

## Pull-out and inspect (F)

Markers on the timeline in `CoachShotgun_Inspect.blend` (`preview_inspect.py`).

| Frame | Kind | What | When in the game | Status |
|---|---|---|---|---|
| 4 | SFX | Pulled out (cloth / leather) | as it comes out | missing |
| 27 | SFX | Hammers cocked | 0.44 s after it comes out | missing |
| 70 | SFX | Hands shift | inspect starts | missing |
| 139 | SFX | Rolled over | 1.2 s in | missing |
| 238 | SFX | Breaks open | 2.85 s in | stand-in: needs `shotgun_open` |
| 299 | SFX | Snaps shut | 3.87 s in | stand-in: needs `shotgun_close` |
| 299 | VFX | Glint at the thumb lever | 3.87 s in | missing (optional) |
