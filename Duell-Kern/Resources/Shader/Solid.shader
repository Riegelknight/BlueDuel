// Everything solid: cards, monsters, panels. Own simple light, no lamp needed. Alpha is always 1, so passthrough never shines through.
Shader "Duell/Solid"
{
    Properties
    {
        _BaseMap ("Bild", 2D) = "white" {}
        _BaseColor ("Farbe", Color) = (1,1,1,1)
        _Lit ("Licht", Range(0,1)) = 1
        _Dissolve ("Aufloesen", Range(0,1)) = 0
        _Grain ("Koernung", Float) = 14
        _UvNoise ("Muster im Bild", Range(0,1)) = 0
        [HDR] _Edge ("Kante", Color) = (1,.55,.15,1)
        _Glow ("Leuchten", Color) = (0,0,0,0)
        _Grey ("Grau", Range(0,1)) = 0
        _Floor ("Boden", Float) = -1000
        _Fine ("Schrift scharf", Range(0,1)) = 0
        _Under ("Darunter", 2D) = "black" {}
        _Peek ("Durchsicht", Range(0,1)) = 0
        [Enum(Off,0,Front,1,Back,2)] _Cull ("Seiten", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_Under);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _Edge, _Glow; float _Lit, _Dissolve, _Grain, _UvNoise, _Grey, _Cull, _Floor, _Fine, _Peek;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 w : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.w = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o;
            }
            float Hash(float3 p) { p = frac(p * .3183099 + .1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            half4 Frag(V i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); clip(i.w.y - _Floor);
                half3 c;
                if (_Fine > .5)
                {
                    // small letters: four finer looks at the picture inside one pixel instead of one soft one, sharp and still calm
                    float2 x = ddx(i.uv), y = ddy(i.uv); c = 0;
                    c += SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv + x * .125 + y * .375, -.8).rgb; c += SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv - x * .125 - y * .375, -.8).rgb;
                    c += SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv + x * .375 - y * .125, -.8).rgb; c += SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv - x * .375 + y * .125, -.8).rgb; c *= .25;
                }
                else c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                // the back of a card turns to glass: its picture shines through, the pattern of the back stays on top of it
                if (_Peek > .001) c = lerp(c, SAMPLE_TEXTURE2D_BIAS(_Under, sampler_BaseMap, i.uv, -.5).rgb, _Peek * .68);
                c *= _BaseColor.rgb;
                float3 n = normalize(i.n) * IS_FRONT_VFACE(front, 1, -1);
                float l = saturate(dot(n, normalize(float3(.35, .85, -.4)))) * .55 + n.y * .12 + .55;
                c *= lerp(1, l, _Lit);
                c = lerp(c, dot(c, half3(.3,.59,.11)).xxx * .8, _Grey);
                float rim = pow(1 - saturate(abs(dot(n, normalize(GetWorldSpaceViewDir(i.w))))), 3);
                c += _Glow.rgb * _Glow.a * (.35 + rim * _Lit);
                if (_Dissolve > 0)
                {
                    float3 p = lerp(i.w * _Grain, float3(i.uv * _Grain, 0), _UvNoise);
                    float d = Noise(p) * .65 + Noise(p * 2.7) * .35 - _Dissolve * 1.08 + .04;
                    clip(d); c = lerp(_Edge.rgb, c, smoothstep(0, .09, d));
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor, _Edge, _Glow; float _Lit, _Dissolve, _Grain, _UvNoise, _Grey, _Cull, _Floor, _Fine, _Peek;
            CBUFFER_END
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float y : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); float3 w = TransformObjectToWorld(i.pos.xyz); o.y = w.y; o.pos = TransformWorldToHClip(w); return o; }
            half4 Frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); clip(i.y - _Floor); return 0; }
            ENDHLSL
        }
    }
}
