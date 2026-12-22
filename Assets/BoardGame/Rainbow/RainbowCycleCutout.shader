// The rainbow from RainbowCycle.shader, cut to the shape in a texture's alpha channel.
// Made for the board's space icons: it reads the same Main Tex / Color / Cutoff properties as
// the Standard shader in Cutout mode, so an icon material can be switched between the two
// shaders without losing anything (see BoardGame > Board Icons in the menu).
Shader "BoardGame/Rainbow/Cycle Cutout"
{
    Properties
    {
        _MainTex ("Icon (alpha = shape)", 2D) = "white" {}
        _Color ("Color (only alpha is used)", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
        _Speed ("Speed (full loops per second)", Float) = 0.1
        _Spread ("Spread (full loops per metre)", Float) = 0.04
        _Direction ("Direction the colours run (world X, Y, Z)", Vector) = (1, 1, 1, 0)
        _HueOffset ("Hue offset (0.5 = opposite colour)", Range(0, 1)) = 0
        _Saturation ("Saturation", Range(0, 1)) = 1
        _Brightness ("Brightness", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "RainbowCycle.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Cutoff;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                UNITY_FOG_COORDS(2)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                clip(tex2D(_MainTex, i.uv).a * _Color.a - _Cutoff);
                fixed4 col = fixed4(RainbowAt(i.worldPos), 1);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
