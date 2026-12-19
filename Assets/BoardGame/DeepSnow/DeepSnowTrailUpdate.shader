// Update shader for the snow trail CustomRenderTexture.
//
// The trail texture stores, per texel, how deep the dent in the snow is, as a fraction of the
// maximum snow height (0 = untouched). Every update it:
//   - reads what the foot camera sees this frame (anything standing in the snow layer),
//   - works out how far below the undisturbed snow surface that is,
//   - keeps the deeper of "the dent that was there" and "the dent being made now",
//   - and slowly refills, as if fresh snow were falling into the dents.
//
// Storing the dent's depth (and not the height of whatever made it) matters for the blurred
// mip levels the snow shader reads: averaging depths gives a shallower, softer dent, which is
// what smoothing should look like.
Shader "BoardGame/DeepSnow/TrailUpdate"
{
    Properties
    {
        _FootDepth ("Foot camera depth texture", 2D) = "black" {}
        _HeightMap ("Snow height map (same one as the snow surface)", 2D) = "gray" {}
        // +1 or -1 per axis: how this texture runs compared with the height map (same as the surface material).
        _AreaDirection ("Trail direction: X sign, Z sign", Vector) = (1, -1, 0, 0)
        // The foot camera starts looking slightly below the ground so that soles resting exactly on
        // it are not cut off. This is that extra depth as a fraction of the max snow height.
        _BelowGround ("Camera range below ground / max height", Float) = 0
        _RefillSeconds ("Seconds for a dent as deep as the max height to refill", Float) = 45
        _RefillBoost ("Refill speed multiplier (set by the Blizzard script)", Float) = 1
        _Soften ("Edge softening (0 = none)", Range(0, 1)) = 1
    }

    SubShader
    {
        Lighting Off
        Blend One Zero

        Pass
        {
            Name "Update"

            CGPROGRAM
            #include "UnityCustomRenderTexture.cginc"
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment frag
            #pragma target 3.0

            UNITY_DECLARE_DEPTH_TEXTURE(_FootDepth);
            float4 _FootDepth_TexelSize;
            sampler2D _HeightMap;
            float4 _AreaDirection;
            float _BelowGround;
            float _RefillSeconds;
            float _RefillBoost;
            float _Soften;

            // How close to the ground the lowest thing at this point is right now: 1 when it
            // touches the ground, falling to 0 at the top of the snow layer, 0 when nothing is there.
            float PressAt(float2 uv)
            {
                float d = SAMPLE_DEPTH_TEXTURE(_FootDepth, uv);
            #if !defined(UNITY_REVERSED_Z)
                d = 1.0 - d;
            #endif
                return saturate(d);
            }

            float4 frag(v2f_customrendertexture IN) : SV_Target
            {
                float2 uv = IN.localTexcoord.xy;
                float2 px = _FootDepth_TexelSize.xy;

                // Blur what the camera sees over its 3x3 neighbourhood. The camera image is hard-edged
                // (each pixel is either under a foot or not), which would show as stair-steps
                // around every dent; blurring turns that edge into a short slope.
                float sharp = PressAt(uv);
                float sides = PressAt(uv + float2(px.x, 0)) + PressAt(uv - float2(px.x, 0))
                            + PressAt(uv + float2(0, px.y)) + PressAt(uv - float2(0, px.y));
                float corners = PressAt(uv + px) + PressAt(uv - px)
                              + PressAt(uv + float2(px.x, -px.y)) + PressAt(uv + float2(-px.x, px.y));
                float blurred = sharp * 0.25 + sides * 0.125 + corners * 0.0625;
                float press = lerp(sharp, blurred, _Soften);

                // How high above the ground the thing is, as a fraction of the max height. The
                // camera's range runs from a little below the ground up to the max height.
                float height = max((1.0 - press) * (1.0 + _BelowGround) - _BelowGround, 0.0);

                // The snow here was "rest" high. Whatever is below the snow surface is the dent.
                float2 heightUV = 0.5 + _AreaDirection.xy * (uv - 0.5);
                float rest = tex2Dlod(_HeightMap, float4(heightUV, 0, 0)).r;
                float dent = saturate(rest - height);

                float previous = tex2D(_SelfTexture2D, uv).r;
                float refill = unity_DeltaTime.x / max(_RefillSeconds, 0.01) * max(_RefillBoost, 0.0);

                return float4(max(previous - refill, dent), 0, 0, 1);
            }
            ENDCG
        }
    }
}
