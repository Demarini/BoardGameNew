// One colour that throbs brighter and dimmer, with brighter bands marching along it.
// Made for the "last player rolled here" marker on the board, so that it reads as an alert
// next to the rainbow everything else uses. Unlit, like the rainbow shaders.
Shader "BoardGame/Rainbow/Pulse"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.05, 0.02, 1)
        _MinBrightness ("Brightness at the dimmest point", Range(0, 1)) = 0.45
        _PulseSpeed ("Pulses per second", Float) = 1.2
        _Flash ("White flash at the peak", Range(0, 1)) = 0.35
        _BandSpread ("Marching bands per metre (0 = none)", Float) = 1.5
        _BandSpeed ("Band speed (bands per second)", Float) = 1.5
        _BandStrength ("Band strength", Range(0, 1)) = 0.5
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

            fixed4 _Color;
            float _MinBrightness;
            float _PulseSpeed;
            float _Flash;
            float _BandSpread;
            float _BandSpeed;
            float _BandStrength;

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
                // 0..1, spending more time near the bottom so each peak reads as a beat.
                float pulse = 0.5 + 0.5 * sin(_Time.y * _PulseSpeed * 6.2831853);
                pulse = pulse * pulse;

                // Bands running diagonally across the board, so they travel along both the
                // X and the Z sides of a space's outline.
                float along = (i.worldPos.x + i.worldPos.z) * _BandSpread - _Time.y * _BandSpeed;
                float band = smoothstep(0.35, 0.65, abs(frac(along) * 2.0 - 1.0));

                float brightness = lerp(_MinBrightness, 1.0, pulse);
                brightness *= lerp(1.0, 0.55 + 0.45 * band, _BandStrength);

                float3 rgb = _Color.rgb * brightness;
                rgb = lerp(rgb, float3(1, 1, 1), _Flash * pulse * band);

                fixed4 col = fixed4(rgb, 1);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
