// What opens under the loser. _Kind 0: an invisible floor that only writes depth, so that the shaft is seen through the hole and nowhere else. 1: the black deep:
// the torn rim of the ground around it. 2: the real floor; its top shows the room (_Room = the empty picture) with cracks in it, only the broken sides are stone. Every piece knows when it breaks off and falls by itself. 3: the hands from below, ghosts that shine a little. 4: the deep, a fine net over the hole behind everything else.
// Nothing here may use clip: with it the graphics chip works out what is hidden as well.
Shader "Duell/Abyss"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Beton, Hoehe im Alpha", 2D) = "gray" {}
        _Kind ("Art", Float) = 0
        _Clock ("Uhr der Bruchstuecke", Float) = 0
        _Room ("Leeres Bild: der echte Raum", Color) = (0,0,0,0)
        _Fade ("Risse sichtbar", Float) = 1
        _Fog ("Sicht nach unten", Float) = 26
        _Lift ("Sturz", Float) = 0
        _Lit ("Schatten sichtbar", Float) = 1
        _Rise ("Arme steigen", Float) = 0
        _Pace ("Sekunden, bis sie oben sind", Float) = 5
        _Feet ("Anteil der Griffe an die Fuesse", Float) = 0
        [Enum(Off,0,Front,1,Back,2)] _Cull ("Seiten", Float) = 0
        _Grab ("Haende schliessen sich", Float) = 0
        _Drag ("Haende ziehen hinab", Float) = 0
        _High ("Haende hoeher", Float) = 0
        _Heavy ("Wie schnell Bruchstuecke fallen", Float) = 1
        _Colors ("Farben schreiben", Float) = 15
        _Src ("", Float) = 1
        _Dst ("", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull] ZWrite On ColorMask [_Colors] Blend [_Src] [_Dst]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _K0 _K1 _K2 _K3 _K4      // every kind a program of its own (Broken.Mat sets it): all in one they cost a third more time on the PICO
            #if defined(_K1)
            #define KIND 1.0
            #elif defined(_K2)
            #define KIND 2.0
            #elif defined(_K3)
            #define KIND 3.0
            #elif defined(_K4)
            #define KIND 4.0
            #else
            #define KIND 0.0
            #endif
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _Room; float _Kind, _Clock, _Fade, _Fog, _Lift, _Lit, _Rise, _Pace, _Feet, _Grab, _Drag, _High, _Heavy, _Colors, _Src, _Dst, _Cull;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 c : COLOR; float4 uv : TEXCOORD0; float4 a : TEXCOORD1; float4 b : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float4 c : COLOR; float4 uv : TEXCOORD0; float3 p : TEXCOORD1; float3 n : TEXCOORD2; float3 rest : TEXCOORD3; float crack : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            float3 Turn(float3 p, float3 axis, float w) { float s, c; sincos(w, s, c); return p * c + cross(axis, p) * s + axis * dot(axis, p) * (1 - c); }
            float Hash(float k, float ph) { return frac(sin(k * 12.9898 + ph * 78.233) * 43758.5453); }
            float Ease(float t) { t = saturate(t); return t * t * (3 - 2 * t); }
            /// Looks through seven layers that lie deeper and deeper. They sink slowly and begin again at the top where nobody sees it.
            half3 Deep(float3 p)
            {
                float3 eye = TransformWorldToObject(GetCameraPositionWS()), d = normalize(p - eye); if (d.y > -.02) return 0; half3 sum = 0; float t = _Time.y;
                for (int k = 0; k < 7; k++)
                {
                    float q = frac((k - _Lift) / 7) , h = 2.6 * exp(q * 3.9); float2 x = (eye + d * ((-h - eye.y) / d.y)).xz / h; float r = length(x), w = 1.1 / (.35 + r) + t * (.05 + .05 * frac(k * .618)) + k * 2.1, s, c; sincos(w, s, c); x = float2(x.x * c - x.y * s, x.x * s + x.y * c);
                    float a = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, x * .16 + k * .37, 3).a, b = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, x * .43 - k * .21 + t * .004, 2).a; float smoke = smoothstep(.635, .77, a * .75 + b * .5) * smoothstep(0, .12, q) * smoothstep(1, .6, q) * exp(-r * r * .35);
                    sum = sum * (1 - smoke * .25) + lerp(half3(.030, .014, .058), half3(.038, .004, .017), frac(k * .381)) * smoke;
                }
                return sum * _Lit * smoothstep(.02, .3, -d.y);
            }
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); ZERO_INITIALIZE(V, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = i.pos.xyz, n = i.n; o.c = i.c; o.uv = i.uv; o.rest = p;
                if (KIND > 3.5) { o.c = float4(Deep(p), 1); o.pos = TransformObjectToHClip(p); o.pos.z = UNITY_RAW_FAR_CLIP_VALUE * o.pos.w; return o; }
                if (KIND > 2.5)
                {
                    // a: place and phase; b: normal of the other pose, when it starts; uv: the other pose, size.
                    // Each hand climbs by strokes of its own: it reaches up open, closes and pulls down hard. The strokes come faster and faster and each gets higher, no two at the same height
                    float t = _Time.y, ph = i.a.w, own = frac(ph * 3.3), s = max(0, _Clock - i.b.w), q = min(s, _Pace), f = (q * (.20 + .15 / _Pace * q) + (s - q) * .50) * (.85 + .3 * frac(ph * 1.7)) + own, k = floor(f), u = frac(f), h = Hash(k, ph), feet = step(Hash(k + 17, ph), _Feet);
                    float reach = Ease(u / .5) * (1 - Ease((u - .6) / .4)), pull = Ease((u - .46) / .12) * (1 - Ease((u - .9) / .1)), climb = pow(saturate(s / _Pace), 1.6), hold = max(_Grab, feet * reach);
                    float grip = lerp(.1 + .12 * sin(t * 2.3 + ph * 5) + .75 * pull, .85, _Grab); n = normalize(lerp(n, i.b.xyz, saturate(grip))); p = (lerp(p, i.uv.xyz, saturate(grip)) + n * .003) * i.uv.w; float under = max(0, -p.y);
                    float lean = -.12 + .12 * sin(t * .9 + ph * 3) * (1 - hold) - .22 * hold - .15 * pull; p = Turn(p, float3(1, 0, 0), lean * exp(-under * .5)); n = Turn(n, float3(1, 0, 0), lean);
                    float w = atan2(i.a.x, i.a.z) + (.6 * sin(ph * 7) + .2 * sin(t * 1.1 + ph)) * (1 - hold); p = Turn(p, float3(0, 1, 0), w); n = Turn(n, float3(0, 1, 0), w);
                    // the arm trails behind like smoke
                    float2 wave = float2(sin(under * 3.1 + ph * 4 + t * 1.9) - sin(ph * 4 + t * 1.9), cos(under * 2.6 + ph * 6 + t * 1.6) - cos(ph * 6 + t * 1.6)) * .09 * under + float2(sin(t * .8 + ph * 2), cos(t * .67 + ph)) * .06 * (1 - hold);
                    float low = lerp(-3.6 - 2 * own, -1.9 - .9 * own, climb), high = low + lerp(.7, .7 + .6 * h, climb); high = lerp(high, -.22 + .10 * own, feet); float top = lerp(lerp(low, high, reach), .9 * own - 1.1, _Grab) + _High;
                    float2 at = i.a.xz * lerp(.75, 1, climb); at = lerp(at, normalize(at) * (.27 + .06 * own), feet * reach); at = lerp(at, normalize(at) * (.27 + .10 * own), _Grab); p.xz += at + wave; p.y += top - 5 * (1 - _Rise) - _Drag; o.crack = 0; o.uv = float4(Ease(s / 1.4) * _Rise, ph, 0, 0);
                }
                else if (KIND > 1.5)
                {
                    float t = _Clock - i.a.z, sag = Ease((t + .45) / .4) * step(-900, -i.a.z); float3 mid = float3(i.a.x, -.08, i.a.y); float f = max(0, t) * _Heavy;
                    float w = length(i.b.xyz); float3 axis = w > 1e-4 ? i.b.xyz / w : float3(1, 0, 0); float turn = sag * .045 + w * f; p = mid + Turn(p - mid, axis, turn); n = Turn(n, axis, turn);
                    p.y -= sag * i.b.w + 4.9 * f * f; p.xz += i.b.zx * .16 * f; o.crack = saturate((_Clock - i.a.w) / .16) * (.0016 + (i.a.z < 900 ? .0065 : .0022) * saturate((_Clock - i.a.w) / 1.2)); if (i.uv.w > .5 && _Clock < i.a.w * step(i.a.w, 900) + step(900, i.a.w) * i.a.z) p = float3(0, -.02, 0);
                }
                
                o.p = p; o.n = n; o.pos = TransformObjectToHClip(p); return o;
            }
            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (KIND < .5) return 0; if (KIND > 3.5) return half4(i.c.rgb, 1);
                float deep = max(0, -i.p.y); float3 n = normalize(i.n), c; float fog = deep / _Fog; fog = exp(-fog * fog); float sky = 1 / (1 + deep * deep * .035);      // light that still falls in from above
                if (KIND > 2.5)
                {
                    // hollow and cold: only the outline shines, wrist and forearm dissolve into mist
                    float3 see = normalize(TransformWorldToObject(GetCameraPositionWS()) - i.p); float rim = pow(1 - abs(dot(n, see)), 2), mist = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(i.rest.x * .9 + i.uv.y, i.rest.y * .5 - _Time.y * .05)).a, bone = dot(i.c.rgb, .4);
                    float left = smoothstep(-.85, -.12, i.rest.y); left = saturate(left * 1.5 - (1 - left) * mist * 1.4) * i.uv.x * fog; c = lerp(float3(.05, .16, .20), float3(.50, .86, .95), rim) * (.07 + rim * 1.05 + .14 * bone * saturate(n.y * .6 + .5)) * (.6 + .7 * mist);
                    return half4(c * left, saturate(.22 + rim * .7) * left);
                }
                float3 T = abs(n.y) > .7 ? float3(1, 0, 0) : normalize(float3(n.z, 0, -n.x)), B = abs(n.y) > .7 ? float3(0, 0, 1) : float3(0, 1, 0); float2 uv = i.uv.xy * .5; const float e = 1.6 / 1024;
                half4 m = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv); float hx = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + float2(e, 0)).a - m.a, hy = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + float2(0, e)).a - m.a;
                float3 N = normalize(n - (T * hx + B * hy) * 3.2); float3 base = m.rgb;
                if (KIND < 1.5)
                {
                    float3 L = normalize(float3(-i.p.x * .5, 2.4, -i.p.z * .5)); c = base * i.c.r * (saturate(dot(N, L) * .8 + .3) * .55 + .03) * float3(.72, .66, .85); return half4(c * exp(-deep * 1.5), 1);
                }
                // the floor. uv.z = metres to the next break, uv.w: 0 top, 1 broken side, 2 underneath, 3 stone
                float broken = step(.5, i.uv.w); base = lerp(base, (m.a * .75 + .1) * float3(.92, .86, .78) * (.75 + .6 * hx * 20), broken * .7);
                float3 L2 = normalize(float3(.35, 1, .25)); float l2 = saturate(dot(N, L2)); c = base * (l2 * .82 + .14) * lerp(1, sky, saturate(deep * 1.5)) * (i.uv.w > 1.5 && i.uv.w < 2.5 ? .35 : 1);
                if (broken < .5)      // the top: the room itself, darker in the cracks, when the piece tilts and the deeper it falls; far down it turns into stone
                {
                    float wob = i.crack * (.25 + 2.6 * pow(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * .37 + .3).a, 1.5)), gap = smoothstep(wob, wob * .45, i.uv.z) * step(1e-4, i.crack), lip = smoothstep(wob * 3.2, wob, i.uv.z) * step(1e-4, i.crack); float dark = lerp(1, (1 - lip * .5) * (1 - gap), _Fade), lit = saturate(saturate(dot(n, L2)) / L2.y); dark *= lit * lit;
                    float k = dark * lerp(1, sky, saturate(deep * 1.5)) * fog, down = smoothstep(.15, 1.1, deep); return half4(lerp(_Room.rgb * k, c * dark * fog, down), lerp(1 - (1 - _Room.a) * k, 1, down));
                }
                return half4(c * fog, 1);
            }
            ENDHLSL
        }
    }
}
