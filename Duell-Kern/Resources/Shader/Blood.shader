// Blood that runs down a tube around the head, see Shows.BloodRain: uv.x around, uv.y up, in strands, thin where the eyes look through. _Age 0..1 opens it.
// It fills the whole picture and therefore has a shader of its own: as one of the forms in Duell/Show it took 29 ms per picture on the PICO, here 6.
Shader "Duell/Blood"
{
    Properties
    {
        [HDR] _BaseColor ("Farbe", Color) = (1,1,1,1)
        [HDR] _Color2 ("Zweite Farbe", Color) = (0,0,0,1)
        _Age ("Offen", Range(0,1)) = 1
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
            TEXTURE2D(_DuellClouds); SAMPLER(sampler_DuellClouds);      // ready made clouds that repeat every 8, see Sheet.Noise
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _Color2; float _Age, _Cull, _Test;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }
            float Clouds(float2 x) { return SAMPLE_TEXTURE2D_LOD(_DuellClouds, sampler_DuellClouds, x / 8, 0).r; }      // around a circle without a seam: a multiple of 8
            half4 Frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float t = _Time.y, age = _Age, a; float3 c = _BaseColor.rgb, c2 = _Color2.rgb;
                    float d = 1 - i.uv.y, s = Clouds(float2(i.uv.x * 24, 3.7)), s2 = Clouds(float2(i.uv.x * 64, 9.1));
                    float strand = pow(s, 1.6) * .9 + s2 * .25; float front = age * (.16 + strand * .95); float e = front - d; float body = smoothstep(-.004, .05, e); float bead = body * smoothstep(.09, .0, e);
                    float sheen = pow(saturate(Clouds(float2(i.uv.x * 40, d * 1.5 - t * .12))), 3); c = lerp(c, c2, saturate(e * 1.7 + s2 * .3 - .1)) * (.55 + sheen * .9) + c * bead * .7; a = body * lerp(.88, .3, smoothstep(.12, .5, d)) * smoothstep(.98, .8, d) + age * .16 * (1 - body);  return half4(c * a, a); }
            ENDHLSL
        }
    }
}
