// Rainbow that loops through the colours over time, and also runs across the surface, so the
// colours appear to travel along the object. Unlit: it looks the same whatever lights are on it
// and costs nothing extra per light.
//
// The same maths is in RainbowCycleUI.shader. Two materials with the same Speed, Spread and
// Direction stay in step with each other; Hue Offset 0.5 puts one on the opposite colour.
Shader "BoardGame/Rainbow/Cycle"
{
    Properties
    {
        _Speed ("Speed (full loops per second)", Float) = 0.1
        _Spread ("Spread (full loops per metre)", Float) = 0.04
        _Direction ("Direction the colours run (world X, Y, Z)", Vector) = (1, 1, 1, 0)
        _HueOffset ("Hue offset (0.5 = opposite colour)", Range(0, 1)) = 0
        _Saturation ("Saturation", Range(0, 1)) = 1
        _Brightness ("Brightness", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "RainbowCycle.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                UNITY_FOG_COORDS(1)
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
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 col = fixed4(RainbowAt(i.worldPos), 1);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }

        // Shadows, so swapping this in for a lit material does not remove the object's shadow.
        UsePass "VertexLit/SHADOWCASTER"
    }
}
