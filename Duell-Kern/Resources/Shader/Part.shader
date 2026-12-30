// Own props (Resources/Teile.bytes): colour per corner, alpha 1 = matt, 0 = shines. Everything below _Floor is cut off, so things can rise out of the ground.
Shader "Duell/Part"
{
    Properties
    {
        _BaseColor ("Farbe", Color) = (1,1,1,1)
        _Glow ("Leuchten", Color) = (0,0,0,0)
        [HDR] _Edge ("Kante", Color) = (1,.55,.15,1)
        _Dissolve ("Aufloesen", Range(0,1)) = 0
        _Grain ("Koernung", Float) = 14
        _Floor ("Boden", Float) = -1000
        _Soft ("Weiche Kante", Float) = 0
        _Emit ("Leuchtkraft", Float) = 1
        _Hole ("Grube: Mitte am Boden, Radius", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor, _Glow, _Edge, _Hole; float _Dissolve, _Grain, _Floor, _Emit, _Soft;
        CBUFFER_END
        struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 pos : SV_POSITION; float4 col : COLOR; float3 n : TEXCOORD0; float3 w : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
        V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.w = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.col = i.col; return o; }
        /// With _Hole: what lies under the floor is only seen through the round opening in it, separately for each eye.
        void Pit(float3 w) { if (_Hole.w <= 0 || w.y >= _Hole.y - .0004) return; float3 e = GetCameraPositionWS(); float2 q = w.xz + (e.xz - w.xz) * saturate((_Hole.y - w.y) / max(.0001, e.y - w.y)) - _Hole.xz; clip(_Hole.w * _Hole.w - dot(q, q)); }
        float Hash(float3 p) { p = frac(p * .3183099 + .1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
        float Noise(float3 x)
        {
            float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(V i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); clip(i.w.y - _Floor - (_Soft > 0 ? _Soft * Noise(i.w * _Grain * 1.7) : 0)); Pit(i.w);
                float3 a = i.col.rgb * (i.col.rgb * (i.col.rgb * .305306011 + .682171111) + .012522878); a *= _BaseColor.rgb; float shine = 1 - i.col.a;
                float3 n = normalize(i.n) * IS_FRONT_VFACE(front, 1, -1); float3 v = normalize(GetWorldSpaceViewDir(i.w)); float3 s = normalize(float3(.35, .85, -.4));
                float l = saturate(dot(n, s)) * .62 + n.y * .14 + .46; float rim = pow(1 - saturate(dot(n, v)), 3);
                float3 c = a * lerp(l, (.62 + .3 * l) * _Emit, shine) + pow(saturate(dot(n, normalize(s + v))), 28) * .16 * (1 - shine) + a * rim * .35;
                c += _Glow.rgb * _Glow.a * (.07 + rim * .6); c += _Edge.rgb * smoothstep(.05, 0, i.w.y - _Floor) * .5;
                float m = max(c.r, max(c.g, c.b)); if (m > .6) c *= (.6 + .38 * (1 - exp(-(m - .6) * 1.6))) / m;      // bright, but never flat
                if (_Dissolve > 0) { float d = Noise(i.w * _Grain) * .65 + Noise(i.w * _Grain * 2.7) * .35 - _Dissolve * 1.08 + .04; clip(d); c = lerp(_Edge.rgb, c, smoothstep(0, .09, d)); }
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); clip(i.w.y - _Floor - (_Soft > 0 ? _Soft * Noise(i.w * _Grain * 1.7) : 0)); Pit(i.w); return 0; }
            ENDHLSL
        }
    }
}
