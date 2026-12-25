// Amedo 2026-12-24
const int WATER_SWELLS = 5;
const float WATER_SHARP = 2.3, WATER_LOWEST = 0.0101, WATER_MIDDLE = 0.284, WATER_PULL = 0.40;

uniform highp vec4 WaterSwells[WATER_SWELLS];
uniform highp vec4 WaterShape;

vec3 WaterSwell(highp vec2 place, float blur)
{
    float height = 0.0;
    vec2 slope = vec2(0.0);
    for (int i = 0; i < WATER_SWELLS; i++)
    {
        highp vec4 s = WaterSwells[i];
        float size = length(s.xy);
        highp float turn = dot(place, s.xy) + s.z;
        float rise = exp(WATER_SHARP * (sin(turn) - 1.0)), lean = WATER_SHARP * rise * cos(turn), shown = s.w * clamp(1.6 - blur * size * 0.4, 0.0, 1.0);
        height += (rise - WATER_MIDDLE) * shown + WATER_MIDDLE * s.w;
        slope += s.xy * (lean * shown);
        place -= s.xy * (lean * s.w * WATER_PULL / (size * size));
    }
    return vec3((height - WATER_LOWEST) / (1.0 - WATER_LOWEST), slope / (1.0 - WATER_LOWEST) * WaterShape.y);
}
