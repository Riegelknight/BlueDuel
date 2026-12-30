// The shaft of the bottomless pit: violet rock that runs downwards like wax, faces in it with burning eyes, red light from below. _Kind 0: the wall. 1: what waits at the bottom.
// Real geometry, no clip (see Abyss.shader).
Shader "Duell/Chasm"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Beton, Hoehe im Alpha", 2D) = "gray" {}
        _Kind ("Art", Float) = 0
        _Deep ("Tiefe", Float) = 3
        _Wake ("Augen offen", Range(0,1)) = 0
        _Hot ("Aufleuchten", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float _Kind, _Deep, _Wake, _Hot;
            CBUFFER_END
            // uv: metres around at the face it belongs to (x), height above the middle of the face (y), both in half widths of the face; z depth 0..1; w around 0..1
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 c : COLOR; float4 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float4 c : COLOR; float4 uv : TEXCOORD0; float3 p : TEXCOORD1; float3 n : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.p = i.pos.xyz; o.n = i.n; o.c = i.c; o.uv = i.uv; o.pos = TransformObjectToHClip(i.pos.xyz); return o; }
            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float t = _Time.y;
                if (_Kind > .5)
                {
                    float r = length(i.uv.xy), w = r * 2.2 - t * .35, s, c; sincos(w, s, c); float2 q = float2(i.uv.x * c - i.uv.y * s, i.uv.x * s + i.uv.y * c);
                    float a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, q * .23 + t * .013).a, b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, q * .6 - t * .02).a, k = smoothstep(.35, .85, a * .6 + b * .5);
                    return half4(lerp(float3(.16, .002, .004), float3(.85, .05, .02), k * k) * (1.15 - .5 * r) + float3(1, .25, .08) * (_Hot * (.25 + k) * saturate(1.1 - r)), 1);
                }
                float d = saturate(i.uv.z); float2 f = i.uv.xy; float ridge = i.c.r, a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(i.uv.w * 5, d * .35)).a, up = saturate(i.n.y * .5 + .55);
                float3 c = lerp(float3(.085, .045, .26), float3(.20, .012, .07), smoothstep(.05, .75, d)) * (.35 + 1.1 * ridge * ridge + .5 * a) + float3(.16, .15, .55) * pow(ridge, 4) * (1 - d) * .8; c *= .5 + up * .8;
                c += float3(.62, .02, .015) * (d * d * (.75 + .4 * sin(t * 2.1 + i.uv.w * 20) * .3) * (.45 + ridge * .7) + _Hot * d);
                // the face: sockets, burning eyes that slant towards the nose, a hole for the nose, a grin
                float x = abs(f.x), in1 = step(x, 1.3) * step(abs(f.y), 1.35); float2 e = float2(x - .43, f.y - .14 - .5 * (x - .43)); float eye = length(e / float2(.27, .125)), lid = smoothstep(.075, .045, e.y);
                float hole = max(x - (-.17 - f.y) * .55, -.42 - f.y), hi = -.62 + .30 * x * x, lo = -.90 + .78 * x * x, grin = min(hi - f.y, f.y - lo), wob = (a - .5) * .06;
                float dark = max(max(smoothstep(1.75, .95, eye), smoothstep(.05, -.02, hole)), smoothstep(-.09, .0, grin)) * in1; c *= 1 - .88 * dark;
                float fire = max(smoothstep(1.0, .62, eye) * lid, smoothstep(.0, .055, grin + wob)) * in1 * _Wake, heart = max(smoothstep(.8, .2, eye) * lid, smoothstep(.03, .09, grin + wob)) * in1; float flick = .85 + .15 * sin(t * 9 + i.c.g * 40) * sin(t * 5.3 + i.c.g * 17);
                c += lerp(float3(.95, .22, .01), float3(1.25, .88, .16), heart) * fire * flick; float halo = saturate(1 - length(f - float2(0, -.1)) * .75); c += float3(.30, .13, .02) * halo * halo * _Wake * flick * in1 * (1 - dark);
                return half4(c * lerp(.35, 1, smoothstep(0, .07, d)), 1);
            }
            ENDHLSL
        }
    }
}
