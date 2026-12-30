// The motorbikes (Resources/Motorrad.bytes): colour per corner with the shadows already in it, alpha 0 = shines, up to 1 = polished paint that mirrors a bright sky. Also half transparent (own bike, one sits on it) and as glass (visor).
Shader "Duell/Lack"
{
    Properties
    {
        _Alpha ("Deckkraft", Range(0,1)) = 1
        _Near ("Nah weg bis", Float) = 0
        _Glass ("Scheibe", Range(0,1)) = 0
        _Depth ("Tiefe schreiben", Float) = 1
        _Lamps ("Lampen an", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Alpha, _Near, _Glass, _Depth, _Lamps;
        CBUFFER_END
        struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 pos : SV_POSITION; float4 col : COLOR; float3 n : TEXCOORD0; float3 w : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
        V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.w = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.col = i.col; return o; }
        // solid things close to the eye go away in fine dots, half transparent ones smoothly
        void Close(float far, float4 pos) { clip(far - _Near); if (_Alpha > .995 && _Glass < .5) clip(smoothstep(_Near, _Near + .3, far) - .98 * frac(52.9829189 * frac(dot(floor(pos.xy), float2(.06711056, .00583715))))); }
        half4 Empty(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); Close(distance(i.w, GetCameraPositionWS()), i.pos); return 0; }
        ENDHLSL
        // only for the half transparent one: first the depth, so that nothing inside shines through
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" } ZWrite On ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Empty
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForward" } Blend One OneMinusSrcAlpha ZWrite [_Depth] ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(V i, FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float far = distance(i.w, GetCameraPositionWS()); Close(far, i.pos);
                float3 a = i.col.rgb * (i.col.rgb * (i.col.rgb * .305306011 + .682171111) + .012522878); float gloss = i.col.a, lamp = step(gloss, .02);
                float3 n = normalize(i.n) * IS_FRONT_VFACE(front, 1, -1), v = normalize(GetWorldSpaceViewDir(i.w)), s = normalize(float3(.35, .85, -.4)), r = reflect(-v, n);
                float edge = pow(1 - saturate(dot(n, v)), 4), l = saturate(dot(n, s)) * .7 + n.y * .16 + .46;
                // what the paint mirrors: dark ground, a bright strip above the horizon, the sky
                float sky = lerp(.05, .5, smoothstep(-.15, .75, r.y)) + .55 * smoothstep(.10, .20, r.y) * smoothstep(.46, .32, r.y); float sun = pow(saturate(dot(r, s)), lerp(8, 160, gloss)) * gloss;
                if (_Glass > .5)
                {
                    float g = saturate(.05 + edge * .42 + sun * .5); return half4(lerp(float3(.45, .75, .9), 1, saturate(sun)) * g, g * .8) * _Alpha;
                }
                float3 c = a * l + (sky * (.045 + .5 * edge) * gloss * gloss + sun * .8) * float3(.94, .98, 1); c = lerp(c, a * (.12 + .93 * _Lamps), lamp);
                float k = _Alpha < .995 ? saturate(_Alpha * (.85 + edge * .6 + lamp * .5)) * smoothstep(_Near, _Near + .55, far) : 1; return half4(saturate(c) * k, k);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Empty
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
