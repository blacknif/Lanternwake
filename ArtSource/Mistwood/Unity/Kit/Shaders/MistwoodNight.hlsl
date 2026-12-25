// Lanternwake - MistwoodNight
// How dark it is outside, and which windows have somebody home. Every window has its own number (0-1): they light up one
// after another at dusk, and a few stay dark all night. The wall and its glow ask the same question, so they always agree.
#ifndef LW_MISTWOOD_NIGHT
#define LW_MISTWOOD_NIGHT
float _MistNight;       // 0 = day, 1 = night. Set every frame by FogLayer (from the ship's clock, so all players agree)
half LitTonight(half window)
{
    if (window < 0.02h || window > 0.80h) return 0;
    return smoothstep(window * 0.95h, window * 0.95h + 0.06h, (half)_MistNight);
}
#endif
