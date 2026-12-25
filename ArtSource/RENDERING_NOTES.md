# Rendering and texturing notes (24 Dec 2026)

What good-looking games do, and where Lanternwake stands. "Have" = in the game or in the Mistwood kit now.

## Textures: how games stop everything looking the same
| Technique | What it does | Us |
|---|---|---|
| One picture per kind of thing | A boat, a floor and a table never share a wood | Have (24 Dec): 8 woods and floors, 2 wallpapers |
| Picture sheets (atlases) | Doors, books, rugs, signs: one sheet, many different pictures | Have: 8 doors, 224 book backs, 6 rugs, 12 paintings, 16 props |
| Trim sheets | One strip texture for all edges and mouldings | Later, if houses need more carved detail |
| Per-piece change | Each plank gets its own tint and its own cut of the grain | Have |
| Big tiles, many stones | A repeat every 5 m, not every 3 m | Have (cobbles) |
| Height blending | Grass and sand grow out of the joints instead of fading | Have (ground shader) |
| Large soft colour patches | Breaks the repeat you see from far away | Have |
| Hex tiling (Mikkelsen 2022) | Random hexagon pieces hide repeats completely; 3 samples per picture | Possible for rock, dirt, bark. Not for bricks or cobbles: it cuts stones apart |
| Decals | Stains, posters, moss, bullet marks on top | Next: goes with the lasting bullet marks |
| Even texel density | Nothing next to each other is much sharper or blurrier | About 400 px a metre on walls and streets, 500 on doors |

## Light
| Technique | What it does | Us |
|---|---|---|
| Glowing surface + halo + sun shafts | A lamp looks like it gives light | Have (MistwoodGlow) |
| Windows that light up at dusk | A village looks lived in at night | Have |
| Probe volumes (APV) | Soft bounced light, so rooms aren't flat | Next big one for interiors |
| Indoor/outdoor light split | Rooms don't get sky light (Genshin marks the insides) | Partly: rooms use their own material |
| Soft shadow cascades, cached | Sharp near, soft far, cheaper far away | URP cascades; caching is not worth writing ourselves |
| Contact shading (SSAO / HBAO) | Darkens corners and under furniture | Have (on in PC quality) |
| Reflections | The harbour mirrored in the sea | Paused, planned next: only near harbours |
| Volumetric fog and god rays | Lamps tint the mist, beams through trees | FogLayer is cheap height fog. Real beams: later, for the forest |

## Speed
| Technique | What it does | Us |
|---|---|---|
| Instanced plants, distance levels | 15,000 plants cheaply | Have |
| Rooms load when near | Nobody pays for 13 furnished homes | Have |
| One material for the village | Few draw calls | Have |
| GPU Resident Drawer + GPU occlusion | Unity 6 hides what's behind houses. Unity warns it can also cost time, so measure | Try when a second village is in |

## Skip
Ray tracing (Genshin left it out to keep its art style), deferred rendering, HDR screens: big work, little gain for this look.

## Sources
- Genshin console talk, summarised: https://nugglet.github.io/posts/2022/12/console_graphics_rendering_pipeline_genshin_impact
- Hex tiling: https://jcgt.org/published/0011/03/05/paper.pdf
- Unity tiling break-up: https://docs.unity3d.com/Packages/com.unity.shadergraph@17.4/manual/Shader-Graph-Sample-Terrain-Solutions.html
- Trim sheets (Sunset Overdrive): https://gdcvault.com/play/1022323/The-Ultimate-Trim-Texturing-Techniques
- Texel density: https://www.strayspark.studio/blog/texture-resolution-guide-games-512-1k-2k-4k
- Unity GPU culling: https://docs.unity3d.com/Manual/urp/gpu-culling.html
