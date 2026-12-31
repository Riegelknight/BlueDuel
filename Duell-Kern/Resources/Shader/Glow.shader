// Light effects: particles, rings, beams and the ground of a field spell. _Form: 0 dot, 1 ring, 2 beam, 3 ground picture (_Solid = how soft its rim is), 4 shield, 5 card place (_Size = width / height, _Cut below 0 = only the line, nothing over the card), 6 soft shadow, 7 rainbow bar (_Size = how full, colour = frame), 8 light through a slit into mist (slit at the bottom, two thirds as wide as the picture), 9 low light rising from an edge (edge at the bottom).
Shader "Duell/Glow"
{
    Properties
    {
        _BaseMap ("Bild", 2D) = "white" {}
        [HDR] _BaseColor ("Farbe", Color) = (1,1,1,1)
        _Form ("Form", Float) = 0
        _Size ("Groesse", Range(0,1)) = 1
        _Cut ("Bodenbild: ab hier vorn und hinten gerade zu Ende", Float) = 2
        _Solid ("Deckkraft", Range(0,1)) = .35
        _ZTest ("Tiefe (4 = verdeckt von dem, was davor steht, 8 = immer zu sehen)", Float) = 4
        _Fore ("Gilt fuer die Tiefe hoechstens als so weit weg, siehe Schrift (0 = wie es liegt)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest [_ZTest] Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BaseColor; float _Form, _Size, _Solid, _Cut, _Fore;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; o.col = i.col; if (_Fore > 0) { float3 v = TransformWorldToView(TransformObjectToWorld(i.pos.xyz)); if (v.z < -.1) { float4 n = TransformWViewToHClip(v * min(1, _Fore / length(v))); o.pos.z = n.z / n.w * o.pos.w; } } return o; }
            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.uv * 2 - 1; float r = length(p), t = _Time.y, a; float3 c = _BaseColor.rgb;
                if (_Form > 8.5)
                {
                    float y = saturate(i.uv.y), up = saturate(1 - y), foot = smoothstep(.16, .02, y); a = saturate((up * up * (.72 + .08 * sin(t * 2.2 + y * 5)) + foot * .5) * _BaseColor.a);
                    return half4(lerp(c, float3(.75, .9, 1) * max(c.r, max(c.g, c.b)), foot * .5) * a, a * .9);
                }
                if (_Form > 7.5)
                {
                    // a lamp behind a slit, shining into mist: brightest at the slit, weaker and wider with the distance, no edge anywhere
                    float y = i.uv.y, x = abs(p.x), far = saturate((y - .36) / .64), wide = .64 + .12 * far, soft = .04 + .26 * far;      // the first third is hidden behind the edge of the disk
                    float side = smoothstep(wide + soft, wide - soft, x) * smoothstep(1, .8, x), fall = exp(-2.3 * far) * smoothstep(1, .45, far);
                    float mist = .84 + .10 * sin(p.x * 5 + t * .5 + sin(y * 6 - t * .7)) + .06 * sin(p.x * 11 - t * .8 + y * 9);
                    a = saturate((side * fall * mist + exp(-far * 9) * smoothstep(wide + .05, wide - .05, x) * .4) * _BaseColor.a); return half4(c * a, a * .9);
                }
                if (_Form > 6.5)
                {
                    // 4 times as wide as high, round ends
                    const float wide = 4; float2 q = float2(p.x * wide, p.y); float d = length(float2(max(abs(q.x) - wide + 1, 0), q.y)); float inside = smoothstep(.84, .79, d), frame = smoothstep(1, .93, d) - inside, full = smoothstep(.004, -.004, i.uv.x - lerp(.024, .976, _Size)) * step(.001, _Size);
                    float h = frac(i.uv.x * .85 - t * .12); float3 rain = saturate(abs(frac(h + float3(0, .667, .333)) * 6 - 3) - 1); rain = lerp(rain, 1, .16) * (.42 + .3 * saturate(q.y + .3)); rain += pow(saturate(1 - abs(frac(i.uv.x * .5 - t * .22) - .5) * 14), 2) * .35;
                    float3 k = lerp(float3(.03, .03, .05), rain, full) * inside + _BaseColor.rgb * frame; return half4(k * _BaseColor.a, max(inside, frame) * _BaseColor.a);
                }
                if (_Form > 5.5) { a = smoothstep(1, .1, r); a *= a * _BaseColor.a * i.col.a; return half4(0, 0, 0, a); }
                if (_Form < .5) { a = saturate(1 - r); a *= a; c += a * a * .6; }
                else if (_Form < 1.5) { float d = abs(r - _Size * .92); a = saturate(1 - d / .07); a = a * a + saturate(1 - d / .25) * .25; a *= step(r, 1); }
                else if (_Form < 2.5) { float w = abs(p.x); a = saturate(1 - w); a = a * a * (.75 + .25 * sin(i.uv.y * 40 - t * 30)); c += pow(saturate(1 - w * 2.5), 2) * .8; }
                else if (_Form < 3.5)
                {
                    float s = sin(t * .35) * .04 * saturate(_Solid * 3 - .1), y = abs(p.y);      // a drawn ground with an edge of its own lies still
                     float2 q = float2(p.x * cos(s) - p.y * sin(s), p.x * sin(s) + p.y * cos(s)) * .5 + .5;
                    float4 pic = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, q); c = pic.rgb * 1.05;
                    a = pic.a * smoothstep(_Size, _Size * (1 - .8 * _Solid), r + sin(atan2(p.y, p.x) * 9 + t) * .015); c += _BaseColor.rgb * max(smoothstep(.12, 0, abs(r - _Size * .86)), smoothstep(.035, 0, abs(y - _Cut + .05)) * .6) * _Solid * 2; a *= smoothstep(_Cut, _Cut - .07, y + sin(p.x * 14 + t) * .006);
                }
                else if (_Form > 4.5) { float2 q = (.5 - abs(i.uv - .5)) * float2(_Size, 1); float e = min(q.x, q.y); a = saturate(1 - abs(e - .035) / .016) + saturate(1 - abs(e - .035) / .06) * .3 + .1; if (_Cut < 0) a = saturate(1 - abs(e - .035) / .016) + saturate(1 - abs(e - .035) / .024) * .3; }
                else { float2 h = frac(i.uv * float2(7, 9) + float2(floor(i.uv.y * 9) * .5, 0)) - .5; float e = smoothstep(.34, .5, max(abs(h.x), abs(h.y))); a = saturate(1 - pow(r, 4)) * (.18 + e * .6); }
                a *= _BaseColor.a * i.col.a; c *= i.col.rgb;
                return half4(c * a, saturate(a * (_Form > 2.5 && _Form < 3.5 ? 1 : _Solid * 2)));
            }
            ENDHLSL
        }
    }
}
