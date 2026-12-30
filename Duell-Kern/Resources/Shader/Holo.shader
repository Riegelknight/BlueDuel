// The figure cut out of the card picture, standing upright: no lines, no flicker, only a gentle swaying. The mask (r) says how much of a point belongs to the figure, the figure is flat like a picture made of light.
// Writes premultiplied colour, so the room shines through where the mask is thin.
Shader "Duell/Holo"
{
    Properties
    {
        _BaseMap ("Bild", 2D) = "white" {}
        _Mask ("Maske", 2D) = "white" {}
        _Sway ("Bewegung", Float) = 1
        _Seed ("Zufall", Float) = 0
        _Dissolve ("Aufloesen", Range(0,1)) = 0
        _Grain ("Koernung", Float) = 14
        [HDR] _Edge ("Kante", Color) = (1,.55,.15,1)
        _Glow ("Leuchten", Color) = (0,0,0,0)
        _Grey ("Grau", Range(0,1)) = 0
        _Guard ("Verteidigung", Range(0,1)) = 0
        _Floor ("Boden", Float) = -1000
        _Through ("Deckkraft", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            CBUFFER_START(UnityPerMaterial)
            float4 _Edge, _Glow; float _Sway, _Seed, _Dissolve, _Grain, _Grey, _Guard, _Floor, _Through;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = i.pos.xyz; float t = _Time.y + _Seed, up = i.uv.y * i.uv.y;      // the feet stand still, the head and what sticks out to the sides moves
                p.x += (sin(t * 1.3) * .012 * up + sin(t * 2.1 + i.uv.y * 5) * .006 * abs(i.uv.x - .5) * 2) * _Sway;
                p.y += (sin(t * 1.7) * .012 * i.uv.y + sin(t * 2.4 + i.uv.x * 6) * .01 * abs(i.uv.x - .5) * 2 * i.uv.y) * _Sway;
                o.w = TransformObjectToWorld(p); o.pos = TransformWorldToHClip(o.w); o.uv = i.uv; return o;
            }
            float Hash(float3 p) { p = frac(p * .3183099 + .1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); clip(i.w.y - _Floor);
                float m = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv).r;
                float a = m; clip(a - .06);
                float3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                c = lerp(c, dot(c, float3(.3,.59,.11)).xxx * .8, _Grey);
                c = lerp(c, dot(c, float3(.3,.59,.11)) * float3(.5,.85,1.3), _Guard * .45);      // in defence it turns cool and blue
                float2 o1 = float2(.012, 0); float rim = a * saturate(1.15 - .25 * (SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv + o1).r + SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv - o1).r + SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv + o1.yx).r + SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv - o1.yx).r)) * 1.6; float3 e = _Edge.rgb / max(1, max(_Edge.r, max(_Edge.g, _Edge.b)));
                c += e * (rim * .1); c += float3(.12,.4,.75) * (rim * .5 * _Guard); c += _Glow.rgb * _Glow.a * (.3 + rim);
                if (_Dissolve > 0) { float d = Noise(i.w * _Grain) * .65 + Noise(i.w * _Grain * 2.7) * .35 - _Dissolve * 1.08 + .04; clip(d); float q = smoothstep(0, .09, d); c = lerp(e * 1.4, c, q); }
                return half4(c * a, a) * _Through;
            }
            ENDHLSL
        }
    }
}
