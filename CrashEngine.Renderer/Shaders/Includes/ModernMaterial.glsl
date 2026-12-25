// Amedo 2026-12-23
#ifdef MODERN_MATERIAL
layout (binding = 10) uniform sampler2D ModernNormalMap;
layout (binding = 11) uniform sampler2D ModernRoughnessMap;
layout (binding = 12) uniform sampler2D ModernOcclusionMap;
layout (binding = 13) uniform sampler2D ModernEmissiveMap;
layout (binding = 14) uniform sampler2D ModernCoverMap;
in highp vec2 CoverUv;
uniform highp vec4 ModernCover;
uniform vec4 ModernHas;
uniform vec4 ModernFactors;
uniform vec3 ModernEmissive;
uniform float ModernShine;

struct ModernSurface
{
    vec3 normal;
    vec3 light;
    float occlusion;
    float roughness;
    float metallic;
    vec3 emissive;
};

const float MODERN_GAMMA = 2.2;

vec3 ModernBump(vec3 n, highp vec3 p, highp vec2 uv)
{
    vec3 t = texture(ModernNormalMap, uv, MipBias).xyz * 2.0 - 1.0;
    t.xy *= ModernFactors.x;
    highp vec3 px = dFdx(p), py = dFdy(p);
    highp vec2 ux = dFdx(uv), uy = dFdy(uv);
    highp vec3 a = cross(py, n), b = cross(n, px);
    float side = dot(cross(px, py), n) < 0.0 ? -1.0 : 1.0;
    highp vec3 along = (a * ux.x + b * uy.x) * side, down = (a * ux.y + b * uy.y) * side;
    highp float len = max(dot(along, along), dot(down, down));
    if (len <= 0.0) return n;
    highp float inv = inversesqrt(len);
    return normalize(along * (inv * t.x) - down * (inv * t.y) + n * t.z);
}

vec3 ModernObjectLight(vec3 n, float ambient)
{
    vec3 light = ObjAmbient * ambient;
    for (int i = 0; i < ObjLightCount; i++) light += ObjLightColor[i] * max(0.0, dot(ObjLightDir[i], n));
    return light;
}

ModernSurface ReadModern(highp vec2 uv)
{
    ModernSurface m;
    float size = max(length(Normal), 1e-6);
    vec3 n = Normal / size;
    m.normal = ModernHas.x > 0.5 ? ModernBump(n, ViewPosition, uv) : n;
    m.occlusion = ModernHas.z > 0.5 ? mix(1.0, texture(ModernOcclusionMap, uv, MipBias).r, ModernFactors.y) : 1.0;
    vec2 rm = ModernHas.y > 0.5 ? texture(ModernRoughnessMap, uv, MipBias).gb : vec2(1.0);
    m.roughness = clamp(rm.x * ModernFactors.z, 0.045, 1.0);
    m.metallic = clamp(rm.y * ModernFactors.w, 0.0, 1.0);
    m.emissive = ModernEmissive * (ModernHas.w > 0.5 ? texture(ModernEmissiveMap, uv, MipBias).rgb : vec3(1.0));
    m.light = vec3(1.0);
    if (ObjLit != 0) m.light = ModernObjectLight(m.normal * size, m.occlusion) / max(ModernObjectLight(Normal, 1.0), vec3(1e-4));
    else if (SunShadows != 0) m.light = vec3(m.occlusion * (0.6 + 0.4 * max(dot(m.normal, SunDir), 0.0)) / (0.6 + 0.4 * max(dot(n, SunDir), 0.0)));
    else m.light = vec3(m.occlusion);
    return m;
}

vec3 ModernHighlight(vec3 n, vec3 v, vec3 l, float nv, float a, vec3 f0)
{
    float nl = dot(n, l);
    if (nl <= 0.0) return vec3(0.0);
    vec3 h = normalize(v + l);
    float nh = max(dot(n, h), 0.0), vh = max(dot(v, h), 0.0);
    float a2 = a * a, d = (nh * a2 - nh) * nh + 1.0;
    float spread = a2 / max(d * d, 1e-7);
    float mask = 0.5 / max(mix(2.0 * nl * nv, nl + nv, a), 1e-4);
    return (f0 + (1.0 - f0) * pow(1.0 - vh, 5.0)) * (spread * mask * nl);
}

vec3 ModernShade(vec3 color, vec3 albedo, ModernSurface m)
{
    vec3 v = normalize(EyePosition - ViewPosition);
    vec3 n = m.normal;
    float nv = clamp(dot(n, v), 0.03, 1.0);
    float a = max(m.roughness * m.roughness, 0.003);
    vec3 f0 = mix(vec3(0.04), pow(max(albedo, vec3(0.0)), vec3(MODERN_GAMMA)), m.metallic);
    vec3 shine = vec3(0.0);
    vec3 r = reflect(-v, n);
    float lit = clamp(dot(color, vec3(1.0)) / max(dot(albedo, vec3(1.0)), 0.01), 0.0, 1.2);
    vec3 around = vec3(mix(0.12, 0.6, smoothstep(-0.4, 0.8, r.y)) * pow(lit, MODERN_GAMMA));
    if (ObjLit != 0)
    {
        for (int i = 0; i < ObjLightCount; i++)
            if (dot(ObjLightDir[i], ObjLightDir[i]) > 1e-8)
                shine += ModernHighlight(n, v, normalize(ObjLightDir[i]), nv, a, f0) * pow(max(ObjLightColor[i], vec3(0.0)) * 0.5, vec3(MODERN_GAMMA));
        vec3 seen = ObjAmbient;
        for (int i = 0; i < ObjLightCount; i++) seen += ObjLightColor[i] * (0.12 + 0.12 * dot(ObjLightDir[i], r));
        around = pow(max(seen, vec3(0.0)) * 0.5, vec3(MODERN_GAMMA));
    }
    else if (SunShadows != 0) shine = ModernHighlight(n, v, SunDir, nv, a, f0) * 0.6;
    vec4 k = m.roughness * vec4(-1.0, -0.0275, -0.572, 0.022) + vec4(1.0, 0.0425, 1.04, -0.04);
    vec2 env = vec2(-1.04, 1.04) * (min(k.x * k.x, exp2(-9.28 * nv)) * k.x + k.y) + k.zw;
    shine += around * max(f0 * env.x + env.y, vec3(0.0)) * m.occlusion;
    shine *= ModernShine * mix(smoothstep(0.0, 0.5, 1.0 - m.roughness) * smoothstep(-0.3, 0.0, dot(n, v)), 1.0, m.metallic); // Amedo 2026-12-24
    if (shine == vec3(0.0) && m.metallic == 0.0) return color;
    return pow(pow(max(color, vec3(0.0)), vec3(MODERN_GAMMA)) * (1.0 - m.metallic) + shine, vec3(1.0 / MODERN_GAMMA));
}
#endif
