// Draws the parts of a card face into its texture (see CardFace.cs).
Shader "Duell/Bake"
{
    Properties { _MainTex ("Bild", 2D) = "white" {} _Color ("Farbe", Color) = (1,1,1,1) }
    SubShader
    {
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One One ZWrite Off ZTest Always Cull Off
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _Color;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(appdata_base i) { V o; o.pos = UnityObjectToClipPos(i.vertex); o.uv = i.texcoord.xy; return o; }
            fixed4 Frag(V i) : SV_Target { return tex2D(_MainTex, i.uv) * _Color; }
            ENDCG
        }
    }
}
