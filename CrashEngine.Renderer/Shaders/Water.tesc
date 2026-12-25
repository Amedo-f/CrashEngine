// Amedo 2026-12-24
#include "Includes/WaterKind.glsl"
layout (vertices = 3) out;

#include "Includes/GlobalUniformsDeclaration.glsl"

in vec3 CornerPosition[];
in vec2 CornerLight[];
in vec2 CornerShore[];
out vec3 PatchPosition[];
out vec2 PatchLight[];
out vec2 PatchShore[];

uniform mat4 StartProjection;
uniform mat4 StartView;
uniform highp vec4 WaterShape;
uniform highp vec4 WaterDetail;

const float MOST_PIECES = 63.0, FOAM_END = 0.78;

float Pieces(vec3 a, vec3 b, float finest)
{
    if (a.x > b.x || a.x == b.x && a.z > b.z)
    {
        vec3 c = a;
        a = b;
        b = c;
    }
    vec3 along = b - a;
    float size = dot(along, along);
    float away = distance(EyePosition, a + along * clamp(dot(EyePosition - a, along) / max(size, 1e-6), 0.0, 1.0));
    return away > WaterDetail.y ? 1.0 : clamp(sqrt(size) / max(away / WaterDetail.x, finest), 1.0, MOST_PIECES);
}

float Side(int from, int to)
{
    float finest = WaterDetail.w;
#ifdef WATER_FOAM
    finest = clamp(distance(CornerPosition[from], CornerPosition[to]) * 0.03 / max(abs(CornerShore[to].x - CornerShore[from].x), 1e-4), 0.1, 0.7);
#endif
    return Pieces(CornerPosition[from], CornerPosition[to], finest);
}

bool Seen()
{
#ifdef WATER_FOAM
    float least = min(CornerShore[0].x, min(CornerShore[1].x, CornerShore[2].x));
    if (least - floor(least + 0.001) > FOAM_END) return false;
#endif
    mat4 toScreen = StartProjection * StartView;
    vec3 low = vec3(1e30), high = vec3(-1e30);
    for (int i = 0; i < 6; i++)
    {
        vec4 p = toScreen * vec4(CornerPosition[i % 3] - vec3(0.0, i < 3 ? 0.0 : WaterShape.y, 0.0), 1.0);
        low = min(low, vec3(p.x - p.w, p.y - p.w, -p.z - p.w));
        high = max(high, vec3(p.x + p.w, p.y + p.w, 0.0));
    }
    return all(lessThan(low, vec3(0.0))) && high.x > 0.0 && high.y > 0.0;
}

void main()
{
    PatchPosition[gl_InvocationID] = CornerPosition[gl_InvocationID];
    PatchLight[gl_InvocationID] = CornerLight[gl_InvocationID];
    PatchShore[gl_InvocationID] = CornerShore[gl_InvocationID];
    if (gl_InvocationID != 0) return;
    if (!Seen())
    {
        gl_TessLevelOuter[0] = gl_TessLevelOuter[1] = gl_TessLevelOuter[2] = gl_TessLevelInner[0] = 0.0;
        return;
    }
    gl_TessLevelOuter[0] = Side(1, 2);
    gl_TessLevelOuter[1] = Side(2, 0);
    gl_TessLevelOuter[2] = Side(0, 1);
    gl_TessLevelInner[0] = max(gl_TessLevelOuter[0], max(gl_TessLevelOuter[1], gl_TessLevelOuter[2]));
}
