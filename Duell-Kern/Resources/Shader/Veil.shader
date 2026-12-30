// The other player is a real person: what is virtual and stands behind them must not be drawn over them. Every part of the body (Veil.cs) is a capsule; whatever lies behind its middle fades back to the real picture there, with a soft rim.
// Drawn among the transparent things from far to near: everything farther away is already in the picture, what is nearer comes later or has written its depth.
Shader "Duell/Veil"
{
    Properties { _Room ("Leeres Bild", Color) = (0,0,0,0) _Reach ("Bleibt bis", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #define PARTS 50
        #define OWN 12      // from here on the own hands (OwnHands.cs), 19 parts each, the forearm first
        CBUFFER_START(UnityPerMaterial)
        float4 _Room; float _Soft, _Behind, _Reach;
        CBUFFER_END
        // both ends with their radius, and how much of the part is there
        float4 _VeilFrom[PARTS], _VeilTo[PARTS]; float _VeilThere[PARTS];
        // towards the elbow it is only guessed: a softer and softer rim. Fingers are known best
        float Soft(int k, float t) { return k >= OWN ? ((k - OWN) % 19 == 0 ? _Soft * (1 + 2 * t) : (k - OWN) % 19 > 3 ? _Soft * .55 : _Soft) : _Soft; }
        // the disk on the arm and the cards in the hand always stay seen before it: an arm covers only what is clearly farther away, a trunk everything right behind it
        float Behind(int k) { return k > 5 && k < 12 ? .5 : _Behind; }
        struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; nointerpolation float part : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
        V Vert(A i)
        {
            V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            int k = (int)(i.pos.z + .5); float4 a = _VeilFrom[k], b = _VeilTo[k]; float3 eye = GetCameraPositionWS(), mid = (a.xyz + b.xyz) * .5, d = mid - eye; float far = max(length(d), .05); d /= far;
            // a plane through the middle of the part that looks at the eye
            float3 along = b.xyz - a.xyz; along -= d * dot(along, d); float len = length(along); float3 u = len > .001 ? along / len : normalize(cross(d, abs(d.y) < .9 ? float3(0, 1, 0) : float3(1, 0, 0))), v = cross(d, u);
            float r = (max(a.w, b.w) + Soft(k, 1)) * (1 + .5 * length(b.xyz - a.xyz) / max(far, .4)) * 1.1; float3 p = mid + u * i.pos.x * (len * (k >= OWN ? .9 : .6) + r) + v * i.pos.y * r;
            o.ray = p - eye; o.part = k + .5; o.pos = TransformWorldToHClip(eye + o.ray * (max(_Reach, far + Behind(k)) / far)); if (_VeilThere[k] < .01) o.pos = float4(2, 2, 2, 1); return o;
        }
        float Body(V i)
        {
            int k = (int)i.part; float4 a = _VeilFrom[k], b = _VeilTo[k];
            // how near the line of sight passes by the middle line of the part
            float3 u = normalize(i.ray), v = b.xyz - a.xyz, w = GetCameraPositionWS() - a.xyz; float s = dot(u, v), c = dot(v, v), t = saturate((dot(v, w) - s * dot(u, w)) / max(c - s * s, 1e-5)); float3 q = v * t - w;
            float d = length(cross(q, u)), r = lerp(a.w, b.w, t), rim = Soft(k, t), x = saturate((r + rim - d) / rim); x = x * x * (3 - 2 * x) * _VeilThere[k]; return x;
        }
        ENDHLSL
        // first the virtual goes ...
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" } Blend Zero OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); return half4(0, 0, 0, Body(i)); }
            ENDHLSL
        }
        // ... then, only while the room is darkened, the player is as dark as everything around them
        Pass
        {
            Tags { "LightMode"="UniversalForward" } BlendOp Max Blend One One ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); clip(Body(i) - .001); return _Room; }
            ENDHLSL
        }
    }
}
