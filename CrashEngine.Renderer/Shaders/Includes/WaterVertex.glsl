// Amedo 2026-12-24
out vec3 Position;
out vec2 Texpos;
out vec4 Color;
out vec4 Emit;
out vec3 Normal;
out vec3 SmoothNormal;
out float GameLit;
out vec3 ShapeNormal;
out vec3 ViewPosition;
out vec2 EnvTexpos;
out mat4 Projection;
out mat4 View;
out mat4 Model;
out highp vec2 WaterAt;
#include "WaterFoam.glsl"
#ifdef WATER_FOAM
out highp vec4 FoamAt;
#else
out highp vec2 WaterUv;
#endif

uniform mat4 StartProjection;
uniform mat4 StartView;
uniform highp mat4 WaterSpace;
uniform highp vec4 WaterDetail;

void PlaceWater(highp vec3 world, vec2 light, highp vec4 shore, bool moves)
{
    WaterAt = (WaterSpace * vec4(world, 1.0)).xz;
    if (moves)
    {
        highp float away = distance(world, EyePosition);
        float shown = 1.0 - smoothstep(0.5, 1.0, away / WaterDetail.y);
        if (shown > 0.0)
        {
            float move = (WaterSwell(WaterAt, max(away / WaterDetail.x, WaterDetail.w)).x - 1.0) * WaterShape.y;
#ifdef WATER_FOAM
            move = move * smoothstep(FOAM_CALM - 0.1, FOAM_CALM + 0.25, shore.x) + FoamSwell(shore.x + FoamBend(WaterAt), FoamTime(WaterAt)).x * FoamShape.y;
#endif
            world.y += move * shown;
        }
    }
    Position = world;
    ViewPosition = world;
    Texpos = vec2(0.0);
    Color = vec4(vec3(light.x), light.y);
    Emit = vec4(0.0);
    Normal = vec3(0.0, 1.0, 0.0);
    SmoothNormal = vec3(0.0);
    ShapeNormal = vec3(0.0);
    GameLit = 0.0;
    EnvTexpos = vec2(0.0);
    Projection = StartProjection;
    View = StartView;
    Model = mat4(1.0);
    gl_Position = StartProjection * StartView * vec4(world, 1.0);
#ifdef WATER_FOAM
    FoamAt = shore;
    highp vec3 toEye = EyePosition - world;
    highp vec4 nearer = StartProjection * StartView * vec4(world + toEye * (0.004 + 0.06 / max(length(toEye), 1.0)), 1.0);
    gl_Position.z = nearer.z / nearer.w * gl_Position.w;
#else
    WaterUv = shore.xy;
#endif
}
