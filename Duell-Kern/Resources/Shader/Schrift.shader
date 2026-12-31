// The numbers on the field: writing from the atlas of TextMesh Pro with a dark rim. _Fore: it is tested against the depth as if it lay only so many metres away from the eye: monsters and effects on the field never cover it, what is held in front of the face does.
Shader "Duell/Schrift"
{
    Properties
    {
        _MainTex ("Zeichen", 2D) = "white" {}
        _Fore ("Gilt fuer die Tiefe hoechstens als so weit weg", Float) = 0
        // TextMesh Pro reads these to know how much room the rim needs
        _FaceDilate ("", Float) = 0
        _OutlineWidth ("", Float) = .4
        _OutlineSoftness ("", Float) = 0
        _GradientScale ("", Float) = 10
        _ScaleRatioA ("", Float) = 1
        _WeightNormal ("", Float) = 0
        _WeightBold ("", Float) = .75
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST; float _Fore, _FaceDilate, _OutlineWidth, _OutlineSoftness, _GradientScale, _ScaleRatioA, _WeightNormal, _WeightBold;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); float3 v = TransformWorldToView(TransformObjectToWorld(i.pos.xyz)); o.pos = TransformWViewToHClip(v); o.uv = i.uv; o.col = i.col;
                if (_Fore > 0 && v.z < -.1) { float4 n = TransformWViewToHClip(v * min(1, _Fore / length(v))); o.pos.z = n.z / n.w * o.pos.w; } return o;
            }
            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float d = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a, w = max(fwidth(d) * .75, .001), face = smoothstep(.45 - w, .45 + w, d), all = smoothstep(.28 - w, .28 + w, d) * i.col.a;
                return half4(i.col.rgb * face * all, all);
            }
            ENDHLSL
        }
    }
}
