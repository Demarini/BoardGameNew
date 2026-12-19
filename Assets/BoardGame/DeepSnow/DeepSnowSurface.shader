// Deep snow surface.
//
// The mesh lies flat on the real ground and is finely subdivided. Each point is raised to the
// snow depth stored in the height map (drifts, hollows, bare patches), and then pushed back
// down wherever the trail texture says something has stood, so players leave trenches and dents.
//
// The trail texture needs mip maps: its smaller, blurrier levels are what turn the hard edge of
// a dent into a slope. Assumes the mesh object is not rotated (its X/Z axes are the world's).
Shader "BoardGame/DeepSnow/Surface"
{
    Properties
    {
        _Color ("Snow colour", Color) = (0.93, 0.96, 1, 1)
        _PackedColor ("Packed snow colour (in the dents)", Color) = (0.72, 0.8, 0.92, 1)
        _PackedDepth ("Dent depth for full packed colour (m)", Float) = 0.08
        _Glossiness ("Smoothness", Range(0, 1)) = 0.2
        _HeightMap ("Snow height map (white = Max Height)", 2D) = "gray" {}
        _Trail ("Trail texture (custom render texture, with mip maps)", 2D) = "black" {}
        _MaxHeight ("Max height (m) - must match the foot camera's range", Float) = 0.4
        _MinThickness ("Packed snow left at the bottom (m)", Float) = 0.02
        _EdgeSoftness ("Dent edge softness in the shading (m)", Range(0.005, 0.15)) = 0.05
        _ShapeSoftness ("Dent edge softness in the shape (m) - at least 1.5x the mesh spacing", Range(0.005, 0.3)) = 0.075
        // World-space square both textures cover: centre X, centre Z, side length.
        _Area ("Area: centre X, centre Z, size", Vector) = (0, 0, 4, 0)
        // +1 or -1 per axis: which way the trail texture runs along world X and world Z.
        _AreaDirection ("Trail direction: X sign, Z sign", Vector) = (1, -1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow
        #pragma target 3.5

        sampler2D _HeightMap;
        sampler2D _Trail;
        float4 _Trail_TexelSize;
        fixed4 _Color;
        fixed4 _PackedColor;
        float _PackedDepth;
        half _Glossiness;
        float _MaxHeight;
        float _MinThickness;
        float _EdgeSoftness;
        float _ShapeSoftness;
        float4 _Area;
        float4 _AreaDirection;

        struct Input
        {
            float3 worldPos;
        };

        // Position inside the covered square: (0,0) at its -X/-Z corner, (1,1) at +X/+Z.
        float2 AreaUV(float2 worldXZ)
        {
            return 0.5 + (worldXZ - _Area.xy) / _Area.z;
        }

        float Inside(float2 uv)
        {
            return step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
        }

        // Undisturbed snow depth in metres.
        float RestHeight(float2 uv)
        {
            return tex2Dlod(_HeightMap, float4(uv, 0, 0)).r * _MaxHeight * Inside(uv);
        }

        // Which blurred level of the trail to read so that one of its pixels is about
        // "softness" metres across.
        float TrailLevel(float softness)
        {
            float metresPerPixel = _Area.z * _Trail_TexelSize.x;
            return log2(max(softness / metresPerPixel, 1.0));
        }

        // How deep the dent here is, as a fraction of the max height (0 = untouched).
        float Pressed(float2 uv, float level)
        {
            float2 trailUV = 0.5 + _AreaDirection.xy * (uv - 0.5);
            return tex2Dlod(_Trail, float4(trailUV, 0, level)).r * Inside(uv);
        }

        // The undisturbed snow, lowered by the dent, but never below a thin packed layer.
        float SnowHeight(float rest, float pressed)
        {
            float lowest = min(rest, _MinThickness);
            return max(rest - pressed * _MaxHeight, lowest);
        }

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);

            float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
            float2 uv = AreaUV(worldPos.xz);

            // The shape uses a blur wider than the mesh spacing, so a dent's wall slopes across
            // a few vertices. A sharper edge would zigzag along the mesh's triangles.
            float pressed = Pressed(uv, TrailLevel(_ShapeSoftness));

            worldPos.y += SnowHeight(RestHeight(uv), pressed);
            v.vertex.xyz = mul(unity_WorldToObject, float4(worldPos, 1.0)).xyz;

            // Flat reference frame; the real slope is worked out per pixel in surf().
            v.normal = float3(0, 1, 0);
            v.tangent = float4(1, 0, 0, -1);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 uv = AreaUV(IN.worldPos.xz);

            // Slope of the snow from four nearby heights. The shading can be a little sharper
            // than the shape, which keeps footprints readable.
            float level = TrailLevel(_EdgeSoftness);
            float2 e = max(_Trail_TexelSize.xy * 1.5, _EdgeSoftness / _Area.z);
            float pRight = Pressed(uv + float2(e.x, 0), level);
            float pLeft = Pressed(uv - float2(e.x, 0), level);
            float pFar = Pressed(uv + float2(0, e.y), level);
            float pNear = Pressed(uv - float2(0, e.y), level);
            float hRight = SnowHeight(RestHeight(uv + float2(e.x, 0)), pRight);
            float hLeft = SnowHeight(RestHeight(uv - float2(e.x, 0)), pLeft);
            float hFar = SnowHeight(RestHeight(uv + float2(0, e.y)), pFar);
            float hNear = SnowHeight(RestHeight(uv - float2(0, e.y)), pNear);
            float slopeX = (hRight - hLeft) / (2.0 * e.x * _Area.z);
            float slopeZ = (hFar - hNear) / (2.0 * e.y * _Area.z);
            float3 worldNormal = normalize(float3(-slopeX, 1.0, -slopeZ));
            // With the flat frame set in vert(), tangent space is (world X, world Z, world Y).
            o.Normal = float3(worldNormal.x, worldNormal.z, worldNormal.y);

            float rest = RestHeight(uv);
            // Where there is next to no snow, show the ground instead of a film lying on it
            // (which would flicker against the ground underneath).
            clip(rest - 0.004);
            float dent = rest - SnowHeight(rest, (pRight + pLeft + pFar + pNear) * 0.25);
            fixed4 c = lerp(_Color, _PackedColor, saturate(dent / max(_PackedDepth, 0.001)));
            o.Albedo = c.rgb;
            o.Metallic = 0;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
