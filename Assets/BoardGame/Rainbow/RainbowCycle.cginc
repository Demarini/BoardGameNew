// Shared by RainbowCycle.shader and RainbowCycleUI.shader.
#ifndef BOARDGAME_RAINBOW_CYCLE_INCLUDED
#define BOARDGAME_RAINBOW_CYCLE_INCLUDED

float _Speed;
float _Spread;
float4 _Direction;
float _HueOffset;
float _Saturation;
float _Brightness;

// Colour of the rainbow at a point in the world, right now.
float3 RainbowAt(float3 worldPos)
{
    float3 dir = normalize(_Direction.xyz + float3(0, 0, 1e-5));
    float hue = dot(worldPos, dir) * _Spread - _Time.y * _Speed + _HueOffset;

    // Three cosine waves a third of a loop apart: a rainbow with no hard bands.
    float3 rgb = 0.5 + 0.5 * cos(6.2831853 * (hue + float3(0.0, 0.3333, 0.6667)));
    // Stretch so one channel is always full and one is always off (fully saturated).
    float lo = min(rgb.r, min(rgb.g, rgb.b));
    float hi = max(rgb.r, max(rgb.g, rgb.b));
    rgb = (rgb - lo) / max(hi - lo, 1e-4);

    rgb = lerp(float3(1, 1, 1), rgb, _Saturation) * _Brightness;
#ifndef UNITY_COLORSPACE_GAMMA
    rgb = GammaToLinearSpace(rgb);
#endif
    return rgb;
}

#endif
