// A skybox that crossfades between two 360-degree panoramas (the same latitude/longitude
// layout as Unity's Skybox/Panoramic). Blend 0 shows the calm sky, 1 the storm sky.
Shader "BoardGame/Skybox Blend Panoramic"
{
    Properties
    {
        _Blend ("Blend (0 = calm, 1 = storm)", Range(0, 1)) = 0
        _Rotation ("Rotation", Range(0, 360)) = 0

        [Header(Calm sky)]
        [NoScaleOffset] _CalmTex ("Calm panorama", 2D) = "grey" {}
        _CalmTint ("Calm tint", Color) = (0.5, 0.5, 0.5, 0.5)
        _CalmExposure ("Calm exposure", Range(0, 8)) = 1

        [Header(Storm sky)]
        [NoScaleOffset] _StormTex ("Storm panorama", 2D) = "grey" {}
        _StormTint ("Storm tint", Color) = (0.5, 0.5, 0.5, 0.5)
        _StormExposure ("Storm exposure", Range(0, 8)) = 1
        _StormRotation ("Storm rotation offset", Range(0, 360)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            sampler2D _CalmTex;
            sampler2D _StormTex;
            half4 _CalmTint;
            half4 _StormTint;
            half _CalmExposure;
            half _StormExposure;
            float _Rotation;
            float _StormRotation;
            half _Blend;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 RotateAroundY(float3 v, float degrees)
            {
                float a = degrees * UNITY_PI / 180.0;
                float s, c;
                sincos(a, s, c);
                return float3(c * v.x - s * v.z, v.y, s * v.x + c * v.z);
            }

            // Direction -> position in a latitude/longitude image (matches Skybox/Panoramic).
            float2 ToLatLong(float3 direction)
            {
                float3 n = normalize(direction);
                float latitude = acos(n.y);
                float longitude = atan2(n.z, n.x);
                float2 sphere = float2(longitude, latitude) * float2(0.5 / UNITY_PI, 1.0 / UNITY_PI);
                return float2(0.5, 1.0) - sphere;
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(RotateAroundY(v.vertex.xyz, _Rotation));
                o.direction = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Sample the top mip directly: the wrap-around seam at the back of the panorama
                // would otherwise pick a tiny mip and show as a line.
                half3 calm = tex2Dlod(_CalmTex, float4(ToLatLong(i.direction), 0, 0)).rgb
                           * _CalmTint.rgb * unity_ColorSpaceDouble.rgb * _CalmExposure;
                half3 storm = tex2Dlod(_StormTex, float4(ToLatLong(RotateAroundY(i.direction, -_StormRotation)), 0, 0)).rgb
                            * _StormTint.rgb * unity_ColorSpaceDouble.rgb * _StormExposure;
                return half4(lerp(calm, storm, saturate(_Blend)), 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
