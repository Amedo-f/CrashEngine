// Amedo 2026-12-24
layout (triangles, fractional_odd_spacing, ccw) in;

#include "Includes/WaterKind.glsl"
#include "Includes/GlobalUniformsDeclaration.glsl"
#include "Includes/WaterWaves.glsl"
#include "Includes/WaterVertex.glsl"

in vec3 PatchPosition[];
in vec2 PatchLight[];
in vec2 PatchShore[];

void main()
{
    vec3 k = gl_TessCoord;
    vec4 shore = vec4(PatchShore[0] * k.x + PatchShore[1] * k.y + PatchShore[2] * k.z, 0.0, 0.0);
#ifdef WATER_FOAM
    vec2 a = PatchPosition[1].xz - PatchPosition[0].xz, b = PatchPosition[2].xz - PatchPosition[0].xz;
    float along = PatchShore[1].x - PatchShore[0].x, across = PatchShore[2].x - PatchShore[0].x, area = a.x * b.y - a.y * b.x;
    float side = floor(min(PatchShore[0].x, min(PatchShore[1].x, PatchShore[2].x)) + 0.001);
    shore = vec4(PatchShore[0] * k.x + PatchShore[1] * k.y + PatchShore[2] * k.z - vec2(side, 0.0), abs(area) > 1e-6 ? vec2(along * b.y - across * a.y, across * a.x - along * b.x) / area : vec2(0.0));
#endif
    PlaceWater(PatchPosition[0] * k.x + PatchPosition[1] * k.y + PatchPosition[2] * k.z, PatchLight[0] * k.x + PatchLight[1] * k.y + PatchLight[2] * k.z, shore, true);
}
