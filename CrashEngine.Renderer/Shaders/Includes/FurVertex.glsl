// Amedo 2026-12-24
#ifdef MODERN_FUR
uniform highp vec4 FurShell;
uniform highp float FurLean;
uniform highp int FurFirst;
#ifndef NO_VERTEX_STORAGE
layout (std430, binding = 5) readonly buffer FurUpBlock { highp uint FurUps[]; };
#endif
layout (binding = 15) uniform sampler2D FurMap;
flat out highp float FurHeight;
out highp vec3 FurStep;
invariant gl_Position;
out float gl_CullDistance[2];

const float FUR_MIDDLE = 0.35;
const float FUR_BEND = 0.8;
const float FUR_DROOP = 0.45;
const float FUR_BEHIND = 0.7;
const float FUR_BALD = 0.02;
const float FUR_LOOSE = 10.0;
const float FUR_DENSE = 24.0;

vec3 FurUp = vec3(0.0);
float FurSize = 0.0;

vec3 FurSkinned(vec3 v, float boneWeight)
{
    if (boneWeight == 0.0) return v;
    return mat3(BoneMatrices[uint(in_BoneMatrixIndices.x)]) * v * in_BoneWeights.x
         + mat3(BoneMatrices[uint(in_BoneMatrixIndices.y)]) * v * in_BoneWeights.y
         + mat3(BoneMatrices[uint(in_BoneMatrixIndices.z)]) * v * in_BoneWeights.z;
}

vec3 FurOutward(vec3 normal, vec3 smoothNormal, float boneWeight)
{
#ifndef NO_VERTEX_STORAGE
    if (FurFirst >= 0)
    {
        vec2 p = unpackSnorm2x16(FurUps[gl_VertexID - FurFirst]);
        vec3 up = vec3(p, 1.0 - abs(p.x) - abs(p.y));
        if (up.z < 0.0) up.xy = (1.0 - abs(up.yx)) * vec2(up.x < 0.0 ? -1.0 : 1.0, up.y < 0.0 ? -1.0 : 1.0);
        return FurSkinned(normalize(up), boneWeight);
    }
#endif
    vec3 up = dot(smoothNormal, smoothNormal) > 1e-6 ? smoothNormal : normal;
    return dot(up, normal) < 0.0 ? -up : up;
}

vec3 FurCurve(vec3 up, vec3 along, float height)
{
    height *= mix(1.0, height, smoothstep(FUR_LOOSE, FUR_DENSE, FurShell.z));
    return normalize(up * (1.0 - FUR_DROOP * height) + along * (FurLean + FUR_BEND * height * min(FurLean * 3.0, 1.0))) * height;
}

vec3 FurOffset(vec3 normal, vec3 smoothNormal, float boneWeight)
{
    FurStep = vec3(0.0);
    FurHeight = FurShell.x > 0.0 ? (ceil(FurShell.x) - float(gl_InstanceID) - FUR_MIDDLE) / FurShell.x : 0.0;
    if (FurHeight <= 0.0) return vec3(0.0);
    vec4 fur = textureLod(FurMap, in_Texpos, 0.0);
    vec3 up = FurOutward(normal, smoothNormal, boneWeight);
    if (dot(up, up) <= 1e-12) return vec3(0.0);
    up = normalize(up);
    FurUp = up;
    FurSize = fur.a;
    vec3 along = FurSkinned(fur.xyz * 2.0 - 1.0, boneWeight);
    vec3 here = FurCurve(up, along, FurHeight) * (FurShell.y * fur.a);
    FurStep = here - FurCurve(up, along, max(FurHeight - 1.0 / FurShell.x, 0.0)) * (FurShell.y * fur.a);
    return here;
}

void FurCull(mat3 model, vec3 at)
{
    FurStep = model * FurStep;
    bool shell = FurHeight > 0.0;
    gl_CullDistance[0] = shell ? dot(normalize(model * FurUp + 1e-9), normalize(EyePosition - at)) + FUR_BEHIND : 1.0;
    gl_CullDistance[1] = shell ? FurSize - FUR_BALD : 1.0;
}
#endif
