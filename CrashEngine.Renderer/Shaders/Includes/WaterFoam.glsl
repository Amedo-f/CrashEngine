// Amedo 2026-12-24
#ifdef WATER_FOAM
uniform highp vec4 FoamShape;
uniform highp vec4 FoamColor;

const float FOAM_MEET = 0.17, FOAM_RUN = 0.35, FOAM_FACE = 0.05, FOAM_BACK = 0.13, FOAM_CALM = 0.35, FOAM_START = 0.74, FOAM_FADE = 0.46, FOAM_END = 0.78, FOAM_SECOND = 0.6;

float FoamTime(highp vec2 place)
{
    return fract(FoamShape.x + 0.3 * sin(place.x * 0.113 + place.y * 0.071) + 0.2 * sin(place.y * 0.157 - place.x * 0.049 + 1.7));
}

float FoamBend(highp vec2 place)
{
    return 0.016 * sin(place.x * 1.13 + place.y * 0.47) + 0.014 * sin(place.y * 1.31 - place.x * 0.73 + 2.1) + 0.007 * sin(place.x * 2.9 - place.y * 2.3 + 0.6);
}

float FoamFront(float time, float reach)
{
    float run = 1.0 - min(time / FOAM_RUN, 1.0);
    return FOAM_MEET - (FOAM_MEET - 0.045) * FoamShape.z * reach * (1.0 - run * run) * (1.0 - smoothstep(FOAM_RUN, 1.0, time));
}

vec2 FoamWave(float shore, float time, float reach)
{
    float away = shore - mix(FOAM_START, FOAM_MEET, time), wide = away < 0.0 ? FOAM_FACE : FOAM_BACK;
    float swell = exp(-away * away / (wide * wide)) * smoothstep(0.0, 0.5, time) * (1.0 - smoothstep(0.82, 1.0, time));
    float edge = shore - FoamFront(time, reach) - 0.03;
    float lip = 0.3 * exp(-edge * edge / 0.0009) * smoothstep(0.0, 0.05, time) * (1.0 - smoothstep(0.2, 0.7, time));
    return vec2(swell + lip, -2.0 * (swell * away / (wide * wide) + lip * edge / 0.0009)) * reach;
}

vec2 FoamSwell(float shore, float time)
{
    return FoamWave(shore, time, 1.0) + FoamWave(shore, fract(time + 0.5), FOAM_SECOND);
}
#endif
