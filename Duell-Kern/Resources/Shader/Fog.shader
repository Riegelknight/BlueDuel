// Fog that lies on the ground around the player, see Gloom. All of it is worked out at the corners of a fine disc and only drawn out in between: it is soft anyway, and for every point of the picture it cost 34 ms on the PICO.
Shader "Duell/Fog"
{
    Properties
    {
        _BaseColor ("Farbe", Color) = (1,1,1,1)
        _Color2 ("Zweite Farbe", Color) = (0,0,0,1)
        _Age ("Offen", Range(0,1)) = 1
        _P ("Mitte, Radius, Hoehe", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_DuellNoise); SAMPLER(sampler_DuellNoise);      // one random value per texel, see Sheet.Noise
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _Color2, _P; float _Age;
            CBUFFER_END
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float4 c : COLOR; float grain : TEXCOORD0; float3 w : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            float H2(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float N2(float2 x) { float2 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return SAMPLE_TEXTURE2D_LOD(_DuellNoise, sampler_DuellNoise, (i + f + .5) / 256, 0).r; }
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.w = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.w); float t = _Time.y, age = _Age; float3 c = _BaseColor.rgb, c2 = _Color2.rgb;
                float3 e = GetCameraPositionWS(); float2 g = o.w.xz, d = g - e.xz; float up = max(e.y - o.w.y, .1), far = distance(g, _P.xy); float mask = smoothstep(_P.z, _P.z * .25, far) * (.55 + .45 * smoothstep(.3, 1.7, far)); if (mask * age < .002) return o;
                float dl = _P.w * .2 * min(sqrt(dot(d, d) + up * up) / up, 3.2), T = 1, late = (1 - age) * .7; float2 wind = (float2(N2(g * .6 + float2(t * .03 + 9, 0)), N2(g * .6 + float2(31, 5 - t * .04))) - .5) * .9; float3 sum = 0;
                [unroll] for (int k = 4; k >= 0; k--)
                {
                    float v = (k + .5) * .2, h = v * _P.w; float2 x = e.xz + d * saturate(1 - h / up) + wind;      // three sizes of cloud, each turned against the others: the grid of the noise is not to be seen
                    float n = N2(x * 1.3 + float2(t * .05, h * 1.5)) * .58 + N2(float2(x.x * .8 - x.y * .6, x.x * .6 + x.y * .8) * 2.9 + float2(17 - t * .07, h * 3)) * .28 + N2(float2(x.x * .28 + x.y * .96, x.y * .28 - x.x * .96) * 6.1 + float2(3, t * .11 + h * 4)) * .14;
                    float q = smoothstep(.12 + v * .34 + late, .78 + v * .2 + late, n) * (1 - v * .5), s = 1 - exp(-q * 4.2 * dl * mask); sum += T * s * lerp(c2, c, saturate(v * .55 + q * .55)); T *= 1 - s;
                }
                // very faint: three shapes that drift around in it, now and then one comes up. Their faces are turned to the player
                float G = 0; float2 y = e.xz + d * saturate(1 - .08 / up);
                [unroll] for (int j = 0; j < 3; j++)
                {
                    float life = saturate(sin(t * .21 + j * 2.1)), w = t * .09 * (j == 1 ? -1 : 1) + j * 2.09 + .9; float2 o; sincos(w, o.x, o.y); float2 q = y - _P.xy - o * (1.25 + .25 * j); float a1 = (q.x * o.y - q.y * o.x) / 1.5, b1 = dot(q, o) / 2.25; a1 += .03 * sin(b1 * 9 + t * 1.7 + j) * saturate(-b1 * 3);
                    float head = 1 - length(float2(a1 / (.135 + .03 * clamp(b1 * 6, -1, 1)), b1 / .19)), body = (1 - abs(a1) / (.08 + .10 * smoothstep(-.14, -.32, b1))) * smoothstep(-.72, -.2, b1) * smoothstep(-.02, -.2, b1) * .6;
                    float hollow = max(smoothstep(1, .3, length(float2((abs(a1) - .052) / .034, (b1 - .02) / .044))), smoothstep(1, .3, length(float2(a1 / .028, (b1 + .095) / .05)))); G = max(G, smoothstep(0, .75, max(head, body)) * (1 - .9 * hollow) * life * life);
                }
                float gh = G * .26 * min(mask * 1.6, 1) * saturate(age * 5 - 4); sum += T * gh * float3(.35, .485, .515); T *= 1 - gh; o.c = float4(max(0, sum), saturate(1 - T)); o.grain = mask; return o;
            }
            half4 Frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float grain = (H2(i.pos.xy) - .5) / 160 * i.grain; return half4(i.c.rgb * (1 + grain), saturate(i.c.a + grain)); }      // the grain hides the steps of dark colours
            ENDHLSL
        }
    }
}
