// The rainbow from RainbowCycle.shader for a UI Image (a panel background).
//
// The Image's sprite still gives the shading and shape; its own colour tint is ignored except
// for alpha, so removing this material from the Image puts the panel back exactly as it was.
Shader "BoardGame/Rainbow/Cycle UI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Speed ("Speed (full loops per second)", Float) = 0.1
        _Spread ("Spread (full loops per metre)", Float) = 0.04
        _Direction ("Direction the colours run (world X, Y, Z)", Vector) = (1, 1, 1, 0)
        _HueOffset ("Hue offset (0.5 = opposite colour)", Range(0, 1)) = 0.5
        _Saturation ("Saturation", Range(0, 1)) = 0.9
        _Brightness ("Brightness", Range(0, 2)) = 0.55
        _SpriteShading ("How much of the sprite's own shading shows", Range(0, 1)) = 1
        _ShadingBoost ("Sprite shading brightness (raise for dark sprites)", Range(0.5, 4)) = 1
        // On for buttons: their hover and pressed tints then still show. Off for panels whose
        // Image colour is an old theme colour that should be ignored.
        [Toggle] _UseTint ("Apply the Image's colour tint", Float) = 0

        // Needed by UI masks.
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "RainbowCycle.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _SpriteShading;
            float _ShadingBoost;
            float _UseTint;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float4 tint : TEXCOORD2;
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
                o.tint = float4(lerp(float3(1, 1, 1), v.color.rgb, _UseTint), v.color.a);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 sprite = tex2D(_MainTex, i.uv);
                // The sprite's brightness, so a shaded button or panel keeps its shading.
                float brightness = saturate(dot(sprite.rgb, float3(0.299, 0.587, 0.114)) * _ShadingBoost);
                float shade = lerp(1.0, brightness, _SpriteShading);
                return fixed4(RainbowAt(i.worldPos) * shade * i.tint.rgb, sprite.a * i.tint.a);
            }
            ENDCG
        }
    }
}
