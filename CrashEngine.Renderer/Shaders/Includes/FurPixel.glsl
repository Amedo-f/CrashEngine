// Amedo 2026-12-24
#ifdef MODERN_FUR
uniform highp vec4 FurShell;
layout (binding = 15) uniform sampler2D FurMap;
layout (binding = 16) uniform sampler2D FurStrands;
flat in highp float FurHeight;
in highp vec3 FurStep;

const float FUR_SHORTEST = 0.06;
const float FUR_ROOT = 0.60;
const float FUR_TIP = 1.65;
const float FUR_RIM = 0.70;
const float FUR_HAIRS = 84.0;
const float FUR_ROUNDING = 0.004;
const float FUR_REACH = 3.0;
const float FUR_JOINS = 1.5;
const float FUR_MOST_JOINS = 4.0;

struct FurHair
{
    float size;
    float height;
    float tint;
    float soft;
};

highp vec2 FurAlong()
{
    precision highp float;
    vec3 x = dFdx(ViewPosition), y = dFdy(ViewPosition), n = cross(x, y), eye = EyePosition - ViewPosition;
    float facing = dot(eye, n);
    vec3 v = FurStep - eye * (dot(FurStep, n) / (abs(facing) > 1e-20 ? facing : 1e-20));
    v *= min(1.0, FUR_REACH * length(FurStep) / max(length(v), 1e-12));
    float a = dot(x, x), b = dot(x, y), c = dot(y, y), vx = dot(v, x), vy = dot(v, y);
    return (dFdx(Texpos) * (c * vx - b * vy) + dFdy(Texpos) * (a * vy - b * vx)) / max(a * c - b * b, 1e-24);
}

FurHair ReadFur()
{
    FurHair f;
    f.size = texture(FurMap, Texpos).a;
    vec2 at = Texpos * FurShell.z, across = dFdx(at), down = dFdy(at);
    vec2 along = FurHeight > 0.0 ? FurAlong() * FurShell.z : vec2(0.0);
    float joins = clamp(ceil(length(along) * FUR_HAIRS * FUR_JOINS), 1.0, FUR_MOST_JOINS);
    vec3 best = vec3(0.0);
    f.height = -1.0;
    for (float i = 0.0; i < joins; i += 1.0)
    {
        float t = i / joins;
        vec3 hair = textureGrad(FurStrands, at + along * t, across, down).rgb;
        float reached = FurHeight > 0.0 ? hair.r + t / FurShell.x : hair.r;
        if (reached <= f.height) continue;
        f.height = reached;
        best = hair;
    }
    f.tint = best.g;
    f.soft = sqrt(3.0 * max(best.b - best.r * best.r - FUR_ROUNDING, 0.0)) + 0.5 * fwidth(f.height);
    return f;
}

#ifdef FUR_DEPTH
bool FurGap(FurHair f)
{
    float covered = f.size < FUR_SHORTEST ? 0.0 : clamp(0.5 + 0.5 * (f.height - FurHeight) / max(f.soft, 1e-4), 0.0, 1.0);
    int samples = int(covered * float(gl_NumSamples) + 0.5);
    gl_SampleMask[0] = (1 << samples) - 1;
    return samples == 0;
}
#endif

vec3 FurShade(vec3 color, FurHair f)
{
    float cover = smoothstep(0.04, 0.30, f.size) * FurShell.w;
    vec3 n = dot(SmoothNormal, SmoothNormal) > 1e-8 ? SmoothNormal : Normal;
    float rim = pow(1.0 - abs(dot(n, normalize(EyePosition - ViewPosition))) / max(length(n), 1e-6), 3.0);
    float light = mix(FUR_ROOT, FUR_TIP, FurHeight) * mix(0.82, 1.18, f.tint);
    return color * mix(1.0, light, cover) * (1.0 + rim * FUR_RIM * cover * FurHeight);
}
#endif
