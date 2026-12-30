// Large effects. _Form: 0 pit, 1 vortex, 2 tornado wall, 3 smoke, 4 flame, 5 magic circle, 6 shield dome, 7 pillar of light, 8 darkened room, 9 rift, 10 slash, 11 shock wave, 12 crack in the ground, 13 water, 14 rays from the centre, 15 line that shines (lightning, strings), 16 sword made of light, 17 star with rings, 18 blood that runs down
// _Age 0..1 opens the effect, _P are free values. Colours are laid over the picture with their own cover, so dark effects work in passthrough as well.
Shader "Duell/Show"
{
    Properties
    {
        [HDR] _BaseColor ("Farbe", Color) = (1,1,1,1)
        [HDR] _Color2 ("Zweite Farbe", Color) = (0,0,0,1)
        _Form ("Form", Float) = 0
        _Age ("Offen", Range(0,1)) = 1
        _P ("Werte", Vector) = (1,1,0,0)
        [Enum(Off,0,Front,1,Back,2)] _Cull ("Seiten", Float) = 0
        [Enum(Always,8,LEqual,4)] _Test ("Tiefe", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull [_Cull] ZTest [_Test]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_DuellNoise); SAMPLER(sampler_DuellNoise);      // one random value per texel, see Sheet.Noise
            TEXTURE2D(_DuellClouds); SAMPLER(sampler_DuellClouds);      // F2 ready made, repeats every 8: for surfaces that fill the picture
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _Color2, _P; float _Form, _Age, _Cull, _Test;
            CBUFFER_END
            float _DuellGround;      // height of the floor, see Stage.Make: smoke fades out just above it instead of being cut off there
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; float3 n : TEXCOORD1; float3 w : TEXCOORD2; float3 o : TEXCOORD3; float3 eye : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.o = i.pos.xyz; o.w = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.w); o.uv = i.uv; o.col = i.col; o.n = TransformObjectToWorldNormal(i.n); o.eye = TransformWorldToObject(GetCameraPositionWS()); return o;
            }
            float H2(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float N2(float2 x) { float2 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return SAMPLE_TEXTURE2D_LOD(_DuellNoise, sampler_DuellNoise, (i + f + .5) / 256, 0).r; }
            float F2(float2 x) { return N2(x) * .55 + N2(x * 2.1 + 7.3) * .29 + N2(x * 4.3 + 1.7) * .16; }
            // noise around a circle without a seam: u 0..1 runs around, n = repeats
            float Around(float u, float y, float n) { float f = abs(frac(u) * 2 - 1); return lerp(F2(float2(u * n, y)), F2(float2((u - 1) * n, y)), smoothstep(.75, 1, frac(u))); }
            float Clouds(float2 x) { return SAMPLE_TEXTURE2D_LOD(_DuellClouds, sampler_DuellClouds, x / 8, 0).r; }      // around a circle without a seam: a multiple of 8
            float Star(float2 p) { float2 c = floor(p), f = frac(p) - .5; float h = H2(c); return h > .86 ? saturate(1 - length(f - (float2(H2(c + 3), H2(c + 9)) - .5) * .6) * 9) * (.6 + .4 * sin(_Time.y * 3 + h * 90)) : 0; }
            half4 Frag(V i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t = _Time.y; float2 p = i.uv * 2 - 1; float r = length(p), ang = atan2(p.y, p.x), u = ang / 6.2831853 + .5; float3 c = _BaseColor.rgb, c2 = _Color2.rgb; float a = 0, cover = 1; float age = _Age;
                if (_Form < .5)            // pit: a disc on the ground looks into a shaft. _P.x depth, .y 1 = space instead of rock
                {
                    float edge = age * (.93 + .07 * Around(u, 3.1, 7)); if (r > edge) { float g = saturate(1 - (r - edge) / .09) * step(.01, age); return half4(c * g * g * i.col.a, g * .35 * i.col.a); }
                    float3 d = normalize(i.o - i.eye); float2 q = i.o.xz / max(edge, .01), e = d.xz; float k = dot(e, e), b = dot(q, e), z = max(b * b - k * (dot(q, q) - 1), 0), s = (-b + sqrt(z)) / max(k, 1e-4); float deep = -d.y * s; float2 hit = q + e * s; float w = atan2(hit.y, hit.x) / 6.2831853 + .5;
                    float rock = Around(w + deep * .05 * _P.y, deep * 2.2 - t * .6 * _P.y, 9), fade = exp(-deep * 1.35 / max(_P.x, .05)); c = _P.y > .5 ? lerp(c2, _BaseColor.rgb, rock * rock) * (.35 + fade) + Star(float2(w * 26, deep * 5 - t * .4)) * 1.4 : c2 * (.35 + rock) * fade + _BaseColor.rgb * pow(fade, 5) * .8;
                    c += _BaseColor.rgb * smoothstep(.08, 0, edge - r) * .9; return half4(c * i.col.a, i.col.a);
                }
                if (_Form < 1.5)           // vortex: arms run inwards. _P.x arms, .y speed, .z hole size
                {
                    float s = u + log(max(r, .02)) * .42 + t * .22 * _P.y; float arm = Around(s * 1, r * 3 - t * .5 * _P.y, max(3, _P.x * 3)); float line2 = pow(saturate(sin((s * _P.x) * 6.2831853) * .5 + .5), 2.5); float hole = smoothstep(_P.z, _P.z + .06, r), out1 = smoothstep(age, age * .55, r);
                    a = (arm * .55 + line2 * .75) * out1; float hot = smoothstep(_P.z + .28, _P.z, r); c = lerp(c, c2, saturate(r * 1.2 - .1)) * (.6 + hot * 2.2); a = saturate(a + hot * .7 * hole); c *= hole; a = lerp(1, a, hole) * smoothstep(1, .92, r) * step(r, age); cover = 1;
                }
                else if (_Form < 2.5)      // tornado wall: uv.x around, uv.y up. _P.x speed, .y thickness
                {
                    float y = i.uv.y; float n = Around(i.uv.x + y * .8 - t * _P.x * .55, y * 3.2 - t * .9, 6), m = Around(i.uv.x + y * 1.7 - t * _P.x * .9, y * 7 - t * 1.6, 12); float3 v = normalize(GetWorldSpaceViewDir(i.w)); float rim = saturate(abs(dot(normalize(i.n), v)) * 1.7);
                    a = smoothstep(.62 - _P.y * .3, .95, n * .62 + m * .5) * smoothstep(0, .1, y) * smoothstep(1, .72, y) * smoothstep(0, .5, rim) * age; c = lerp(c2, c, saturate(n * 1.5 - .25)); a *= .85;
                }
                else if (_Form < 3.5) { float n = F2(p * 1.9 + i.col.a * 9 + float2(0, -t * .35)); a = saturate((1 - r) * 1.7) * smoothstep(.95 - i.col.a, 1.25 - i.col.a, n + (1 - r) * .45); c *= i.col.rgb * (.65 + n * .6); a *= _BaseColor.a * smoothstep(0, .13, i.w.y - _DuellGround); return half4(c * a, a); }
                else if (_Form < 4.5) { float2 q = float2(p.x, i.uv.y); float n = F2(float2(q.x * 2.4 + _P.x, q.y * 2.6 - t * 2.4 + _P.x * 3)); float s = 1 - abs(q.x) / (.72 * (1 - q.y * .62)); a = saturate((s * .95 + n * .85 - q.y * 1.05 - .15) * 2.4) * smoothstep(0, .06, q.y); c = lerp(c2, c, saturate(a * 1.3 - .2)); c += saturate(a - .75) * 1.6; a *= age * i.col.a; cover = .45; }
                else if (_Form < 5.5)      // magic circle: rings, a star with _P.x points, marks around, writes itself with _Age
                {
                    float w = fwidth(r) * 1.2 + .004; float draw = step(u, age * 1.02); float ring = saturate(1 - abs(r - .95) / (w + .012)) + saturate(1 - abs(r - .78) / (w + .006)) * step(frac(1 - u), age * 1.02) + saturate(1 - abs(r - .4) / (w + .006)); float n = _P.x, sg = 6.2831853 / n; float sp = t * _P.y; float line1 = 0;
                    [unroll] for (int k = 0; k < 2; k++) { float b = ang + sp * (k ? -1 : 1) + k * sg * .5; b = frac(b / sg) * sg - sg * .5; float2 q = float2(cos(b), sin(b)) * r; line1 += saturate(1 - abs(q.x - .78 * cos(sg * .5) * (k ? .72 : 1)) / (w + .005)) * step(r, .785); }
                    float m = frac(u * 24 + sp * .5), id = floor(u * 24 + sp * .5); float2 g = float2((m - .5) * 2, (r - .865) / .06); float h = H2(float2(id, 3)); float mark = step(abs(g.x), .55) * step(abs(g.y), .8) * step(.42, frac(sin(dot(floor((g + 1) * float2(2, 2.5)), float2(12.9, 78.2)) + h * 40) * 437.5));
                    if (_P.z > .5) { ring *= step(.6, r); line1 = 0; } a = saturate(ring + line1 * .8 + mark * .75) * draw + saturate(1 - r) * .12 * age * step(_P.z, .5);      // _P.z = 1: only the rim a *= step(r, 1); c *= 1 + ring * .4; cover = .45;
                }
                else if (_Form < 6.5)      // shield dome: combs, bright where something hits (_P.xyz direction, _P.w strength)
                {
                    float3 v = normalize(GetWorldSpaceViewDir(i.w)), n = normalize(i.n); float rim = pow(1 - abs(dot(n, v)), 2.2); float2 q = i.uv * float2(22, 11); q.x += .5 * fmod(floor(q.y), 2); float2 f = abs(frac(q) - .5); float comb = smoothstep(.36, .5, max(f.x * .9 + f.y * .5, f.y)); float hit = saturate(1 - distance(normalize(i.o), normalize(_P.xyz + 1e-4)) * 1.1) * _P.w;
                    a = (rim * .75 + comb * (.16 + rim * .5) + .05 + hit * (.4 + comb)) * smoothstep(1 - age - .04, 1 - age + .04, 1 - saturate(i.o.y * .5 + .5) + .02); c += c2 * hit * 2; a *= .5; cover = .35;
                }
                else if (_Form < 7.5) { float3 v = i.eye - i.o; float f = saturate(abs(dot(normalize(i.o.xz + 1e-4), normalize(v.xz + 1e-4)))); float y = i.uv.y; float s = Around(i.uv.x, y * .7 - t * 1.3, 14); a = pow(f, 1.6) * (.35 + s * .8) * pow(saturate(1 - y), _P.x) * age * smoothstep(0, .02, y); c = lerp(c, 1.2, pow(f, 9) * .5); a *= .5; cover = .3; }
                else if (_Form < 8.5) { float y = normalize(i.o).y; a = _BaseColor.a * age * smoothstep(-1.1, .25, y + .35); float3 d = normalize(i.o); c = c * (.7 + .3 * y) + (_P.x > .5 ? Star(float2(atan2(d.z, d.x) * 14, y * 22)) * a * 1.3 : 0); return half4(c * a, a); }
                else if (_Form < 9.5)      // rift standing upright: a tear in the air. _P.x width
                {
                    float y = p.y; float half1 = _P.x * age * (1 - y * y) * (.75 + .35 * F2(float2(y * 3, t * .4))); float d = abs(p.x + (N2(float2(y * 5, 2)) - .5) * .12) - half1; float ins = smoothstep(.01, -.02, d); float n = F2(float2(length(p) * 3 - t * 1.4, ang * 1.6)); float3 dark = c2 * (.4 + n) + Star(p * 9 + t * .2) * .9;
                    float g = saturate(1 - abs(d) / .05); float halo = saturate(1 - d / .22) * (1 - ins) * .5 * step(.02, age) * step(abs(y), .98) * smoothstep(1, .7, abs(y)); a = saturate(ins + g + halo); c = lerp(c * (g * 1.8 + halo), dark + c * g * 1.6, ins); return half4(c * (ins + (1 - ins) * a), a * lerp(.5, 1, ins)) * i.col.a * smoothstep(.01, .12, age);
                }
                else if (_Form < 10.5) { float d = abs(r - .8); float s = frac(u + .25); float along = smoothstep(0, .08, age * .62 - s) * smoothstep(.62, 0, age * .62 - s + max(0, age - .6)); a = saturate(1 - d / (.13 * sin(saturate(s / .5) * 3.14159) + .005)) * step(s, .5) * along * step(r, 1); c += pow(a, 3) * 1.2; a *= smoothstep(1, .7, age); cover = .3; }
                else if (_Form < 11.5) { float3 v = normalize(GetWorldSpaceViewDir(i.w)); float f = 1 - abs(dot(normalize(i.n), v)); a = pow(f, 3.2) * (1 - age); cover = .25; }
                else if (_Form < 12.5)     // cracks: run outwards from the centre and glow
                {
                    if (r > age) return 0; float n = 1e3; [unroll] for (int k = 0; k < 7; k++) { float b = (k + .35 * sin(k * 7.1 + _P.x)) / 7 * 6.2831853; float da = ang - b; da = atan2(sin(da), cos(da)); float wob = (N2(float2(r * 9, k * 5 + _P.x)) - .5) * .5; n = min(n, abs(da + wob) * r); } float wd = .028 * (1 - r / max(age, .01)) + .003; a = saturate(1 - n / max(wd, .001)) * step(r, age); float g = saturate(1 - n / .13) * step(r, age) * .35 * (1 - r); float3 k2 = c2; c = lerp(c * 1.3, k2, saturate(a * 1.6 - .6)); float al = saturate(a + g); return half4(c * al, saturate(a + g * .3)) * _BaseColor.a;
                }
                else if (_Form < 13.5) { float n = F2(float2(i.uv.x * 7 + t * .3, i.uv.y * 3 - t * 1.1)), m = F2(i.uv * float2(16, 7) + float2(-t * .7, -t * 2)); float foam = smoothstep(.55, .8, m * .6 + i.uv.y * .62 * _P.x + n * .15); c = lerp(lerp(c2, c, n), 1.05, foam); a = saturate(.72 + foam * .3) * age * smoothstep(0, .04, i.uv.y) * smoothstep(1, .93, i.uv.y + m * .12) * i.col.a; cover = 1; }
                else if (_Form > 21.5)     // ball of flame. _P.x eats it up, _P.y a number of its own
                {
                    float3 v = normalize(GetWorldSpaceViewDir(i.w)), o = normalize(i.o); float f = abs(dot(normalize(i.n), v)); float n = Clouds(float2(o.x * 2.1 + o.z * 1.3 + _P.y, o.y * 2.4 - t * 1.7)), m = Clouds(float2(o.z * 4.6 - o.x * 2.2, o.y * 4.4 - t * 3.1 + _P.y)); float k = n * .65 + m * .45;
                    a = smoothstep(_P.x * 1.05 - .12, _P.x * 1.05 + .16, k + f * .12) * smoothstep(0, .45, f + k * .25 - .12); float hot = saturate(k * 1.5 - .35 - _P.x * .7 + f * .45); c = lerp(c2 * .55, c, hot) + pow(hot, 3) * 1.1; cover = .8;
                }
                else if (_Form > 20.5)     // wall of flame that runs outwards: uv.x around, uv.y up
                {
                    float y = i.uv.y, n = Clouds(float2(i.uv.x * 24, y * .9 - t * 2.1 + _P.y)), m = Clouds(float2(i.uv.x * 64, y * 2.2 - t * 3.6)); float k = n * .75 + m * .35; a = smoothstep(.02, .38, k * 1.25 - y * .95 - _P.x * .9 + .08) * smoothstep(0, .05, y); c = lerp(c2 * .7, c, saturate(k * 1.9 - y * .7 - .25)) + pow(saturate(k * 1.3 - y), 3) * 1.2; cover = .7;
                }
                else if (_Form > 19.5)     // jets of an explosion: streaks shoot along them, the ends are torn
                {
                    float y = i.uv.y, id = i.col.r * 37; float3 v = normalize(GetWorldSpaceViewDir(i.w)); float f = max(0, dot(normalize(i.n), v)); float n = Clouds(float2(i.uv.x * 8 + id * 4, y * 1.5 - t * 2.8 + id)), m = Clouds(float2(i.uv.x * 8 + id * 19, y * .55 - t * 2.2 + id * 3)); float k = n * .5 + m * .6;
                    a = smoothstep(.0, .22, age * 1.25 - y - (1 - k) * .35) * smoothstep(_P.x * 1.15 - .15, _P.x * 1.15 + .12, k + (1 - y) * .12) * smoothstep(.04, .5, f + (k - .5) * .35) * smoothstep(1.02, .55, y + (1 - k) * .28); float hot = saturate(m * 1.7 - .45 - y * .25); c = lerp(c2 * .5, c, hot) + pow(hot, 4) * (1.6 - y); i.col.a = 1; cover = .85;
                }
                else if (_Form > 17.5)     // a tube around the head: uv.x around, uv.y up. Runs down in strands, thin where the eyes look through
                {
                    float d = 1 - i.uv.y, s = Around(i.uv.x, 3.7, 26), s2 = Around(i.uv.x, 9.1, 60); float strand = pow(s, 1.6) * .9 + s2 * .25; float front = age * (.16 + strand * .95); float e = front - d; float body = smoothstep(-.004, .05, e); float bead = body * smoothstep(.09, .0, e);
                    float sheen = pow(saturate(Around(i.uv.x, d * 1.5 - t * .12, 40)), 3); c = lerp(c, c2, saturate(e * 1.7 + s2 * .3 - .1)) * (.55 + sheen * .9) + c * bead * .7; a = body * lerp(.88, .3, smoothstep(.12, .5, d)) * smoothstep(.98, .8, d) + age * .16 * (1 - body); cover = 1;
                }
                else if (_Form > 16.5)     // eight rays, white in the middle, rings in the second colour
                {
                    float k = abs(sin(ang * 4)) * r; float rays = saturate(1 - k * 14) * pow(saturate(1 - r), .8) + saturate(1 - k * 60) * saturate(1 - r); float core = smoothstep(.17, .09, r); float w = fwidth(r) + .008; float ring = saturate(1 - abs(r - .42) / (w * 1.6)) + saturate(1 - abs(r - .6) / (w * 2.2)) * .6 + saturate(1 - abs(r - .84) / (w * 2.6)) * .4;
                    float glow = pow(saturate(1 - r), 3) * .55; a = saturate(core + rays + glow) + ring * .8; c = lerp(c2, c, saturate((core + rays + glow) / max(a, .01))) + core * .6; a *= step(r, .99) * age; cover = .6;
                }
                else if (_Form > 15.5)     // uv.y 0 = point, 1 = pommel; the sheet is .56 times as wide as high. White inside (_P.y = 1: black), frayed glowing rim
                {
                    float y = i.uv.y, x = abs(p.x) * .28, j = (N2(float2(y * 24, t * 5 + _P.x * 7)) - .5) * .016 + (N2(float2(y * 70 + p.x * 3, t * 9 + _P.x)) - .5) * .009;
                    float b = y < .74 ? x - .047 * pow(saturate(y / .66), .62) : x - .034 * saturate((.98 - y) / .24), g = length(float2(max(x - .185, 0), y - .745)) - .043 * pow(saturate(1 - x / .185), 1.7); float d = min(b, g) + j;
                    float in1 = smoothstep(.004, -.004, d), halo = exp(-max(d, 0) * 42); a = saturate(in1 + halo * .6); c = lerp(c * (.75 + halo * .5), _P.y > .5 ? float3(.02, .03, .035) : 1.5, smoothstep(.001, _P.y > .5 ? -.007 : -.017, d)); a *= smoothstep(1, .6, abs(p.x)) * smoothstep(0, .015, y) * smoothstep(1, .93, y) * age; cover = lerp(.35, .95, in1);
                }
                else if (_Form > 14.5) { float d = abs(p.y); a = saturate(1 - d * 4) + pow(saturate(1 - d), 3) * .45; c += saturate(1 - d * 5) * .8; cover = .3; }
                else { float s = Around(u + t * .03 * _P.y, 1.5, _P.x), q = pow(saturate(s * 1.5 - .3), 2); a = q * saturate(1 - r / max(age, .01)) + pow(saturate(1 - r / max(age * .35, .01)), 2); cover = .25; }
                a *= _BaseColor.a * i.col.a; return half4(c * a, saturate(a * cover));
            }
            ENDHLSL
        }
    }
}
