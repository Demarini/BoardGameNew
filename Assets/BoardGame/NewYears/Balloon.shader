// Party balloons. The colour of each balloon is stored in the mesh's vertex colours, so every
// balloon and string in the set is one mesh and one draw call.
//
// Shading is faked (a fixed "light" from above, a highlight and a bright rim), so the balloons
// look the same for every player whatever their light settings, and cost nothing per light.
// They sway gently: UV.x is how much a vertex moves (0 at the knot where the strings are tied,
// 1 at the balloon), UV.y is a per-balloon offset so they do not all move together.
Shader "BoardGame/NewYears/Balloon"
{
    Properties
    {
        _SwayAmount ("Sway distance (m)", Float) = 0.12
        _SwaySpeed ("Sway speed", Float) = 0.9
        _Shine ("Highlight strength", Range(0, 2)) = 0.8
        _Rim ("Rim brightness", Range(0, 1)) = 0.35
        _Ambient ("Brightness of the unlit side", Range(0, 1)) = 0.55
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

            float _SwayAmount;
            float _SwaySpeed;
            float _Shine;
            float _Rim;
            float _Ambient;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float3 worldNormal : TEXCOORD0;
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

                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float phase = v.uv.y * 6.2831853;
                float t = _Time.y * _SwaySpeed;
                worldPos.x += sin(t + phase) * _SwayAmount * v.uv.x;
                worldPos.z += sin(t * 0.73 + phase * 1.7) * _SwayAmount * v.uv.x;

                o.worldPos = worldPos;
                o.pos = UnityWorldToClipPos(float4(worldPos, 1));
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 lightDir = normalize(float3(0.35, 0.85, -0.4));

                float diffuse = saturate(dot(n, lightDir)) * (1.0 - _Ambient) + _Ambient;
                float highlight = pow(saturate(dot(n, normalize(lightDir + viewDir))), 48.0) * _Shine;
                float rim = pow(1.0 - saturate(dot(n, viewDir)), 3.0) * _Rim;

                // Vertex alpha is 0 on the strings: they get no highlight or rim.
                float glossy = i.color.a;
                fixed4 col = fixed4(i.color.rgb * diffuse + (highlight + rim * i.color.rgb) * glossy, 1);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
