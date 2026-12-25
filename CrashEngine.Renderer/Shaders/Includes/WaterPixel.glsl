// Amedo 2026-12-24
#ifdef MODERN_WATER
#include "WaterWaves.glsl"
#include "WaterFoam.glsl"
layout (binding = 10) uniform sampler2D WaterNormalMap;
layout (binding = 11) uniform sampler2D WaterNet;
in highp vec2 WaterAt;
uniform highp mat4 WaterSpace;
uniform highp vec4 WaterDrift;
uniform vec4 WaterTint;
uniform vec4 WaterShallow;
uniform vec4 WaterGlint;
uniform vec3 WaterSun;

const float WATER_NEAR = 9.0;
const vec3 WATER_SKY = vec3(0.40, 0.56, 0.98), WATER_FROTH = vec3(0.90, 0.97, 1.0), WATER_CREST = vec3(0.56, 0.80, 1.0), WATER_DEEP = vec3(0.02, 0.38, 0.75);

layout (binding = 13) uniform highp sampler2D WaterDeep;
uniform highp vec4 WaterLens;
uniform vec4 WaterFlowTurn;
layout (binding = 15) uniform highp sampler2D WaterFlow;

highp float WaterBehind(highp vec2 uv)
{
    highp float d = texture(WaterDeep, uv).r;
    return d >= 1.0 ? 1e5 : WaterLens.y / (d * 2.0 - 1.0 + WaterLens.x);
}

#ifndef WATER_FOAM
float WaterLight(highp vec2 at)
{
    float net = max(texture(Texture[0], at * 1.55 + WaterDrift.z, MipBias).a, 0.75 * texture(Texture[0], vec2(-at.y, at.x) * 1.12 - WaterDrift.z, MipBias).a);
    return net * mix(net, 1.0, 0.35);
}
#endif

#ifdef WATER_FOAM
in highp vec4 FoamAt;
uniform highp float FoamStream;
uniform highp vec4 FoamSpan;
uniform highp vec4 FoamBackX;
uniform highp vec4 FoamBackZ;
uniform highp vec4 WaterFlowPlace;

float FoamMuch(float shore, float time, float front, float size)
{
    float away = shore - mix(FOAM_START, FOAM_MEET, time), behind = shore - front;
    float cap = (away < 0.0 ? exp(-away * away / (FOAM_FACE * FOAM_FACE)) : exp(-away / FOAM_BACK)) * smoothstep(0.3, 0.9, time) * 0.72;
    float soft = mix(FOAM_FACE, FOAM_FACE * size, smoothstep(0.0, 0.3, time)), before = min(behind, 0.0) / soft;
    float wash = exp(-max(behind, 0.0) / mix(FOAM_BACK, 0.09 * size, smoothstep(0.0, 0.5, time)) - before * before) * mix(0.72, 0.42, smoothstep(FOAM_RUN, 1.0, time)) * (1.0 - smoothstep(0.9, 1.0, time));
    return max(cap, wash);
}

vec4 WaterColor()
{
#ifdef WATER_PIECES
    highp vec4 place = FoamAt;
#else
    highp vec4 place = vec4(fract(FoamAt.x), FoamAt.y, 0.0, 0.0);
    highp vec2 a = dFdx(ViewPosition.xz), b = dFdy(ViewPosition.xz), across = vec2(dFdx(FoamAt.x), dFdy(FoamAt.x));
    highp float area = a.x * b.y - a.y * b.x;
    if (abs(area) > 1e-9) place.zw = vec2(across.x * b.y - across.y * a.y, across.y * a.x - across.x * b.x) / area;
#endif
    float time = FoamTime(WaterAt), second = fract(time + 0.5), first = FoamFront(time, 1.0), other = FoamFront(second, FOAM_SECOND), size = FoamSpan.x;
    highp vec2 at = vec2((place.x - 0.5 * (first + other)) * FoamSpan.y, (place.y + FoamStream) * FoamSpan.z);
    if (FoamBackX.w > 0.0)
    {
        highp vec2 local = vec2(dot(vec3(WaterAt, 1.0), FoamBackX.xyz), dot(vec3(WaterAt, 1.0), FoamBackZ.xyz)), told = texture(WaterFlow, (local - WaterFlowPlace.xy) * WaterFlowPlace.zw).xy;
        highp vec2 toward = vec2(dot(told, WaterFlowTurn.xy), dot(told, WaterFlowTurn.zw));
        at = WaterAt * 0.3 - toward / max(length(toward), 1e-3) * (FOAM_MEET - 0.5 * (first + other)) * FoamSpan.y;
    }
    vec4 picture = texture(Texture[0], at, MipBias);
    float lace = picture.a * 0.7 + texture(Texture[0], at.yx * 1.7 + 0.37, MipBias).a * 0.3;
    float light = FoamColor.w > 0.5 ? texture(WaterNet, WaterAt * WaterShape.x * 1.55 + WaterDrift.z, MipBias).a : 0.0;
    if (place.x > FOAM_END) discard;

    float shore = place.x + FoamBend(WaterAt) * size + (FoamColor.w < 0.5 && FoamSpan.w > 0.5 ? FOAM_MEET * 0.85 : 0.0), front = min(first, other), behind = shore - front;
    vec2 swell = FoamSwell(shore, time);
    float inside = smoothstep(-0.004, 0.004, behind / size), edge = smoothstep(0.0, FoamSpan.w > 0.5 ? 0.004 : 0.02, place.x), sea = 1.0 - smoothstep(FOAM_FADE, FOAM_END, place.x);
    float ground = 0.0, reach = FOAM_MEET - (FOAM_MEET - 0.045) * FoamShape.z, dry = smoothstep(FOAM_RUN, 1.0, time);
    if (FoamSpan.w > 0.5)
    {
        highp float self = 1.0 / gl_FragCoord.w;
        ground = max(WaterBehind(gl_FragCoord.xy / Resolution) - self, 0.0) / self * abs(EyePosition.y - ViewPosition.y);
    }
    float onSand = 1.0 - smoothstep(0.10, 0.35, ground), left = (shore - reach) / (0.011 * size);
    float open = step(0.5, FoamColor.w), off = (1.0 - onSand) * open * step(0.5, FoamSpan.w), came = clamp((FOAM_MEET - front) / (FOAM_MEET - 0.045), 0.0, 1.0), touch = place.x / (mix(0.035, 0.10, came) * size), thin = behind / (0.007 * size);
    float much = max(max(FoamMuch(shore, time, first, size), FoamMuch(shore, second, other, size) * 0.85), 0.09 * sea * FoamColor.w) * FoamShape.w * max(inside, off);
    float white = smoothstep(1.0 - much - 0.05, 1.0 - much + 0.13, lace) * smoothstep(0.02, 0.12, much);
    white = max(white, exp(-thin * thin) * inside * mix(0.45, 0.95, came) * (1.0 - off));
    float mark = exp(-left * left) * smoothstep(0.0, 0.08, dry) * (1.0 - smoothstep(0.35, 0.8, dry)) * smoothstep(0.35, 0.65, lace) * onSand * FoamShape.w * FoamColor.w;
    white = max(white, 0.8 * mark) * sea;
    white = max(white, off * smoothstep(1.02 - 0.9 * exp(-touch), 1.25 - 0.9 * exp(-touch), lace + 0.2));

    vec2 lean = place.zw * swell.y * FoamShape.y;
    vec3 n = normalize(vec3(-lean.x, 1.0, -lean.y)), v = normalize(EyePosition - ViewPosition);
    vec3 water = WaterShallow.rgb * mix(0.95, 1.40, clamp(swell.x, 0.0, 1.0)) * mix(1.12, 0.92, clamp(dot(n, v), 0.0, 1.0));
    water += vec3(0.42, 0.62, 0.52) * light * (1.0 - smoothstep(0.1, 0.6, place.x)) * 0.55;
    water *= 1.0 - 0.25 * smoothstep(1.0 - much - 0.22, 1.0 - much, lace) * smoothstep(0.02, 0.12, much);

    float calm = 0.62 * off * smoothstep(-0.02, 0.10, shore), shown = mix(0.22, 0.36, smoothstep(0.0, 0.16, behind)) + 0.35 * swell.x + 0.30 * light;
    float film = clamp(max(calm + 0.25 * light * off, shown * smoothstep(0.0, mix(0.004, 0.12, off), behind / size)), 0.0, 0.88) * sea * FoamColor.w;
    float wet = mix(0.12, 0.22, smoothstep(0.0, FOAM_RUN, time) * (1.0 - dry)) * smoothstep(reach - 0.006 * size, reach + 0.012 * size, shore) * (1.0 - inside) * sea * onSand * (1.0 - film) * open;
    vec4 color = vec4(water * film, film + wet);
    color = vec4(mix(color.rgb, FoamColor.rgb * picture.rgb, white), mix(color.a, 1.0, white));
    return vec4(color.rgb / max(color.a, 1e-4), color.a * edge);
}
#else
layout (binding = 12) uniform sampler2D WaterScene;
layout (binding = 14) uniform samplerCube WaterSky;
uniform highp vec4 WaterBelow;
uniform highp vec4 WaterRiver;
uniform vec4 WaterEdge;
uniform highp vec4 FoamShape;
in highp vec2 WaterUv;

vec3 WaterLit = vec3(0.0);

const vec3 WATER_KEEP = vec3(1.7, 1.0, 0.8);
const int WATER_STEPS = 8;

vec4 WaterMirror(highp vec3 r)
{
    highp mat4 seen = Projection * View;
    highp float reach = 0.3, before = 0.0;
    for (int i = 0; i < WATER_STEPS; i++)
    {
        highp vec4 p = seen * vec4(ViewPosition + r * reach, 1.0);
        highp vec2 uv = p.xy / p.w * 0.5 + 0.5;
        if (p.w <= 0.0 || any(greaterThan(abs(uv - 0.5), vec2(0.5)))) break;
        if (p.w > WaterBehind(uv))
        {
            highp float near = before, far = reach;
            for (int k = 0; k < 4; k++)
            {
                highp float middle = (near + far) * 0.5;
                p = seen * vec4(ViewPosition + r * middle, 1.0);
                uv = p.xy / p.w * 0.5 + 0.5;
                if (p.w > WaterBehind(uv)) far = middle;
                else near = middle;
            }
            highp float gap = abs(p.w - WaterBehind(uv));
            vec2 edge = smoothstep(0.5, 0.38, abs(uv - 0.5));
            return vec4(texture(WaterScene, uv).rgb, edge.x * edge.y * (1.0 - smoothstep(0.5, 1.5, gap)));
        }
        before = reach;
        reach *= 1.8;
    }
    return vec4(0.0);
}

highp vec2 WaterSpot(highp vec2 at, float level)
{
    return (at - vec2(mod(level, 2.0) < 0.5 ? WaterDrift.x : WaterDrift.y, 0.0)) * exp2(-level) + 0.37 * level;
}

float WaterTouch(float deep, highp vec2 one, highp vec2 two, float share, float open)
{
    highp float time = WaterRiver.w;
    float uneven = sin(WaterAt.x * 1.7 + WaterAt.y * 0.9 + time * 0.30) + sin(WaterAt.y * 2.3 - WaterAt.x * 1.1 - time * 0.23);
    float wide = mix(0.09, 0.20, open) * (1.0 + 0.30 * sin(time * 0.90 + WaterAt.x * 0.35 - WaterAt.y * 0.28) + 0.18 * uneven);
    float much = 0.86 * exp(-deep / wide) * WaterEdge.w;
    if (much < 0.03) return 0.0;
    float lace = mix(texture(WaterNet, one * 0.42, MipBias).a, texture(WaterNet, two * 0.42, MipBias).a, share);
    float white = smoothstep(1.0 - much - 0.08, 1.0 - much + 0.22, lace);
    float ring = smoothstep(0.72, 1.0, sin(deep * 46.0 - time * 2.20 + uneven * 0.8)) * smoothstep(0.03, 0.08, deep) * (1.0 - open) * 0.45 * much * (0.4 + lace);
    return clamp(max(white, ring) + 0.75 * (1.0 - smoothstep(0.006, 0.03, deep)), 0.0, 1.0);
}

vec4 WaterColor()
{
    highp vec2 wind = WaterShape.zw, side = vec2(-wind.y, wind.x);
    highp vec3 toEye = EyePosition - ViewPosition;
    highp float away = length(toEye);
    vec3 v = toEye / away;
    vec3 swell = WaterSwell(WaterAt, length(fwidth(WaterAt)));
    float open = WaterBelow.w;

    float zoom = max(log2(away / WATER_NEAR), 0.0), level = min(floor(zoom), 6.0), next = clamp(zoom - level, 0.0, 1.0), scale = exp2(-level);
    highp vec2 at = vec2(dot(WaterAt, wind), dot(WaterAt, side)) * WaterShape.x;
    vec2 bend = vec2(dot(swell.yz, wind), dot(swell.yz, side)) * 0.05;
    highp vec2 near = WaterSpot(at + bend, level), far = WaterSpot(at + bend, level + 1.0);
    highp vec2 gx = dFdx(at + bend) * exp2(MipBias) * scale, gy = dFdy(at + bend) * exp2(MipBias) * scale;
    highp vec2 firstLace = WaterAt + vec2(WaterDrift.x / 0.42, 0.0), secondLace = vec2(-WaterAt.y, WaterAt.x) * 1.3 + 0.37;
    float share = 0.4;
    vec4 paint;
    vec2 bump;
    if (WaterRiver.x != 0.0)
    {
        highp vec2 told = texture(WaterFlow, WaterUv).xy, along = vec2(dot(told, WaterFlowTurn.xy), dot(told, WaterFlowTurn.zw));
        highp float turn = fract(WaterRiver.z + 0.35 * sin(WaterAt.x * 0.21) + 0.35 * sin(WaterAt.y * 0.17 + 1.3)), other = fract(turn + 0.5);
        along *= WaterRiver.x * WaterRiver.y * WaterShape.x;
        highp vec2 run = vec2(dot(along, wind), dot(along, side));
        highp vec2 one = at - run * (turn - 0.5), two = at - run * (other - 0.5) + 0.41;
        float most = abs(turn * 2.0 - 1.0), even = 1.0 / sqrt(most * most + (1.0 - most) * (1.0 - most));
        paint = mix(textureGrad(Texture[0], one * scale, gx, gy), textureGrad(Texture[0], two * scale, gx, gy), most);
        bump = mix(textureGrad(WaterNormalMap, one * scale, gx, gy).xy, textureGrad(WaterNormalMap, two * scale, gx, gy).xy, most);
        if (next > 0.01)
        {
            paint = mix(paint, mix(textureGrad(Texture[0], one * scale * 0.5, gx * 0.5, gy * 0.5), textureGrad(Texture[0], two * scale * 0.5, gx * 0.5, gy * 0.5), most), next);
            bump = mix(bump, mix(textureGrad(WaterNormalMap, one * scale * 0.5, gx * 0.5, gy * 0.5).xy, textureGrad(WaterNormalMap, two * scale * 0.5, gx * 0.5, gy * 0.5).xy, most), next);
        }
        bump = (bump * 2.0 - 1.0) * even;
        near = one * scale;
        far = near * 0.5;
        firstLace = (wind * one.x + side * one.y) / WaterShape.x;
        secondLace = (wind * two.x + side * two.y) / WaterShape.x;
        share = most;
    }
    else
    {
        highp vec2 cross = vec2(at.x * 0.57 - at.y * 0.82, at.x * 0.82 + at.y * 0.57) * 0.74 + vec2(WaterDrift.w, 0.61), crossNear = (cross + bend) * scale + 0.23 * level, crossFar = (cross + bend) * scale * 0.5 + 0.23 * (level + 1.0);
        highp vec2 cx = vec2(gx.x * 0.57 - gx.y * 0.82, gx.x * 0.82 + gx.y * 0.57) * 0.74, cy = vec2(gy.x * 0.57 - gy.y * 0.82, gy.x * 0.82 + gy.y * 0.57) * 0.74;
        vec4 other = mix(textureGrad(Texture[0], crossNear, cx, cy), textureGrad(Texture[0], crossFar, cx * 0.5, cy * 0.5), next);
        paint = mix(textureGrad(Texture[0], near, gx, gy), textureGrad(Texture[0], far, gx * 0.5, gy * 0.5), next);
        vec2 turned = mix(textureGrad(WaterNormalMap, crossNear, cx, cy).xy, textureGrad(WaterNormalMap, crossFar, cx * 0.5, cy * 0.5).xy, next) * 2.0 - 1.0;
        bump = mix(textureGrad(WaterNormalMap, near, gx, gy).xy, textureGrad(WaterNormalMap, far, gx * 0.5, gy * 0.5).xy, next) * 2.0 - 1.0;
        bump = bump * 0.78 + vec2(turned.x * 0.57 - turned.y * 0.82, turned.x * 0.82 + turned.y * 0.57) * 0.62;
        paint.rgb = max(paint.rgb * mix(0.72, 1.18, other.b), (paint.rgb + min(other.rgb, WATER_DEEP)) * 0.5);
    }
    bump = vec2(-bump.x, bump.y) * WaterTint.w * mix(0.6, 1.0, open);
    vec2 slope = swell.yz + wind * bump.x + side * bump.y;
    vec3 lean = vec3(slope.x, 0.0, slope.y) * mat3(WaterSpace);
    vec3 n = normalize(vec3(-lean.x, 1.0, -lean.z));
    float facing = clamp(dot(n, v), 0.0, 1.0), lines = clamp(dot(paint.rgb, vec3(0.5, 0.5, 0.0)) * 1.3 - 0.25, 0.0, 1.0) * mix(0.35, 1.0, open);

    float thick = 1e4, deep = 1e4, touch = 1e4;
    vec3 below = vec3(0.0), keep = vec3(0.0);
    if (WaterBelow.x > 0.0)
    {
        highp vec2 here = gl_FragCoord.xy / Resolution;
        highp float self = 1.0 / gl_FragCoord.w, behind = WaterBehind(here);
        vec2 turned = (View * vec4(n.x, 0.0, n.z, 0.0)).xy;
        highp vec2 bent = here + turned * WaterLens.zw * (clamp(behind - self, 0.0, 2.0) * 0.35 * WaterBelow.y / self);
        highp float seen = WaterBehind(bent);
        if (seen < self) { bent = here; seen = behind; }
        touch = min(abs(behind - self) * away / self, 1e4) * v.y;
        thick = min(abs(seen - self) * away / self, 1e4);
        deep = thick * v.y;
        thick = mix(thick, deep, 0.55 * exp(-deep * 1.5));
        keep = exp2(-thick * WaterBelow.x * WATER_KEEP);
        highp vec3 floorAt = ViewPosition - v * thick;
        float net = keep.g > 0.02 ? WaterLight((WaterSpace * vec4(floorAt, 1.0)).xz * WaterShape.x * mix(0.5, 1.4, open) + bump * 0.02) * smoothstep(0.02, 0.5, deep) : 0.0;
        below = texture(WaterScene, bent).rgb * (0.88 + net * vec3(1.2, 1.5, 1.35));
    }

    vec3 color = paint.rgb * WaterTint.rgb * mix(0.66, 1.22, smoothstep(0.05, 0.62, mix(0.4, swell.x, open))) * mix(1.12, 0.82, facing);
    vec3 calm = normalize(mix(n, vec3(0.0, 1.0, 0.0), 0.4 * smoothstep(14.0, 70.0, away)));
    float real = clamp(keep.g * 4.0, 0.0, 1.0), seen = mix(0.55, 0.92, smoothstep(0.0, 0.8, sqrt(max(v.y, 0.0)))) * (1.0 - 0.75 * smoothstep(40.0, 260.0, away)) * mix(0.12, 1.0, smoothstep(0.16, 0.62, swell.x)) * WaterShallow.w * open * (1.0 - real);
    if (seen > 0.01) color = mix(color, WaterShallow.rgb * mix(0.62, 1.25, swell.x) + lines * 0.4, 0.72 * seen) + vec3(0.55, 0.95, 0.68) * WaterLight(at + bend * 1.6) * seen;
    color = mix(color, WaterShallow.rgb * mix(0.8, 1.1, facing), 0.75 * sqrt(keep.b));

    float across = dot(swell.yz, wind) / (0.10 * max(WaterShape.y, 0.1)), crest = smoothstep(0.26, 0.56, swell.x) * exp(-across * across) * open, distant = smoothstep(14.0, 70.0, away);
    color = mix(color, WATER_CREST, crest * clamp(mix(0.04, 0.30, distant) + 2.0 * lines, 0.0, 0.9));
    color = mix(color, WATER_FROTH, 0.9 * smoothstep(0.55, 0.85, crest * 0.6 + lines * 0.6));

    color *= 1.0 - keep;
    WaterLit = below * keep;
    float glass = 0.02 + 0.98 * pow(1.0 - clamp(dot(calm, v), 0.0, 1.0), 5.0);
    if (WaterBelow.z > 0.0)
    {
        vec3 r = reflect(-v, normalize(mix(n, vec3(0.0, 1.0, 0.0), 0.35 + 0.4 * distant)));
        r.y = abs(r.y);
        vec3 seenThere = textureLod(WaterSky, r, 1.5).rgb;
        float much = min(glass * WaterBelow.z, 0.75) * (1.0 - 0.8 * smoothstep(50.0, 260.0, away));
        if (WaterBelow.x > 0.0 && open < 1.0 && much > 0.05)
        {
            vec4 near = WaterMirror(r);
            seenThere = mix(seenThere, near.rgb, near.a * smoothstep(0.05, 0.1, much));
        }
        color *= 1.0 - much;
        WaterLit = mix(WaterLit, seenThere, much);
    }
    else color = mix(color, WATER_SKY, 0.42 * pow(1.0 - facing, 4.0));

    float shine = pow(max(dot(reflect(-v, n), WaterSun), 0.0), 110.0) * WaterGlint.w;
    if (shine > 0.02)
    {
        float coarse = max(log2(away / 6.0), 0.0);
        shine *= 0.35 + 1.5 * smoothstep(0.50, 0.62, mix(textureLod(WaterNormalMap, near * 4.7 + WaterDrift.z * 3.0, coarse).x, textureLod(WaterNormalMap, far * 4.7 + WaterDrift.z * 3.0, coarse).x, next));
    }
    float glint = smoothstep(0.15, 0.60, shine) * 0.95;
    color = mix(color, mix(WaterGlint.rgb, vec3(1.0, 0.97, 0.88), smoothstep(0.6, 1.0, shine)), glint);
    WaterLit *= 1.0 - glint;
    float alpha = WaterBelow.x > 0.0 ? smoothstep(0.0, 0.03, touch) : FoamShape.w;
    if (WaterEdge.w > 0.0 && touch < 1.2)
    {
        float white = WaterTouch(touch, firstLace, secondLace, share, open);
        color = mix(color, WaterEdge.rgb * mix(0.86, 1.0, white), white);
        WaterLit *= 1.0 - white;
        alpha = max(alpha, white * smoothstep(0.0, 0.004, touch));
    }
    return vec4(color, alpha / max(Color.a, 0.004));
}
#endif
#endif
