// Amedo 2026-12-24
#include "Includes/WaterKind.glsl"
#include "Includes/TwinMaterial.glsl"
#include "Includes/GlobalUniformsDeclaration.glsl"

layout (location = 0) in vec3 in_Position;
layout (location = 1) in vec4 in_Color;
layout (location = 2) in vec2 in_Texpos;

uniform mat4 StartModel;
uniform TwinMaterial twin_material;
#ifndef WATER_FOAM
uniform highp vec4 WaterFlowPlace;
#endif

#ifdef WATER_PIECES
out vec3 CornerPosition;
out vec2 CornerLight;
out highp vec2 CornerShore;
#else
#include "Includes/WaterWaves.glsl"
#include "Includes/WaterVertex.glsl"
#endif

void main()
{
    vec3 light = in_Color.rgb * twin_material.double_color;
    if (ObjLit != 0)
    {
        vec3 seen = ObjAmbient;
        for (int i = 0; i < ObjLightCount; i++) seen += ObjLightColor[i] * max(0.0, dot(ObjLightDir[i], vec3(0.0, 1.0, 0.0)));
        light = in_Color.rgb * seen;
    }
#ifdef WATER_FOAM
    light *= 1.6;
#endif
    vec2 shade = vec2(min(max(light.r, max(light.g, light.b)), 1.0), in_Color.a * twin_material.base_color.a);
#ifdef WATER_FOAM
    highp vec2 shore = in_Texpos;
#else
    highp vec2 shore = (in_Position.xz - WaterFlowPlace.xy) * WaterFlowPlace.zw;
#endif
    vec3 world = (StartModel * vec4(in_Position, 1.0)).xyz;
#ifdef WATER_PIECES
    CornerPosition = world;
    CornerLight = shade;
    CornerShore = shore;
#else
    PlaceWater(world, shade, vec4(shore, 0.0, 0.0), false);
#endif
}
