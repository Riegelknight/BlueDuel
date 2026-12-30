// A monster one can look through: the same pictures as Duell/Solid, but only its front skin is drawn, half transparent, brighter at the rims, and it fades away close to the eye.
Shader "Duell/Ghost"
{
    Properties
    {
        _BaseMap ("Bild", 2D) = "white" {}
        _BaseColor ("Farbe", Color) = (1,1,1,1)
        _Alpha ("Deckkraft", Range(0,1)) = .5
        _Dissolve ("Aufloesen", Range(0,1)) = 0
        _Grain ("Koernung", Float) = 14
        [HDR] _Edge ("Kante", Color) = (1,.55,.15,1)
        _Glow ("Leuchten", Color) = (0,0,0,0)
        _Grey ("Grau", Range(0,1)) = 0
        _Floor ("Boden", Float) = -1000
        _Near ("Nah weg bis", Float) = .5
        _Cut ("Feld der Textur, das fehlt: bis u, ab v", Vector) = (0,2,0,0)
        _Cull ("Seiten", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BaseColor, _Edge, _Glow, _Cut; float _Alpha, _Dissolve, _Grain, _Grey, _Floor, _Near, _Cull;
        CBUFFER_END
        struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 w : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
        V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.w = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o; }
        float Hash(float3 p) { p = frac(p * .3183099 + .1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float Noise(float3 x) { float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y), lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z); }
        /// How much is left after dissolving; also cuts what is under the floor or too close to the eye.
        float Rest(float3 w, float2 uv) { clip(max(uv.x - _Cut.x, _Cut.y - uv.y)); clip(w.y - _Floor); clip(distance(w, GetCameraPositionWS()) - _Near); float d = 1; if (_Dissolve > 0) { d = Noise(w * _Grain) - _Dissolve * 1.08 + .04; clip(d); } return d; }
        ENDHLSL
        // first only the depth, so that no arm shines through the chest
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" } ZWrite On ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); Rest(i.w, i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForward" } Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(V i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float d = Rest(i.w, i.uv); half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                float3 n = normalize(i.n) * IS_FRONT_VFACE(front, 1, -1); c *= saturate(dot(n, normalize(float3(.35, .85, -.4)))) * .55 + n.y * .12 + .55; c = lerp(c, dot(c, half3(.3,.59,.11)).xxx * .8, _Grey);
                float rim = pow(1 - saturate(abs(dot(n, normalize(GetWorldSpaceViewDir(i.w))))), 2.5); c += _Glow.rgb * _Glow.a * (.35 + rim);
                float a = saturate(_Alpha * (.75 + rim * .7)) * smoothstep(_Near, _Near + .9, distance(i.w, GetCameraPositionWS())); if (_Dissolve > 0) { float e = smoothstep(.09, 0, d); c = lerp(c, _Edge.rgb, e); a = max(a, e * .8); }
                return half4(c * a, a);
            }
            ENDHLSL
        }
    }
}
