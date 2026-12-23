// The light of one beam at a point in the air. Shared by the cone and the dust, so both show the same lens pattern.
#ifndef TIGHTBEAM_LIGHT_INCLUDED
#define TIGHTBEAM_LIGHT_INCLUDED

TEXTURE2D(_Lens);
SAMPLER(sampler_Lens);

CBUFFER_START(UnityPerMaterial)
float4 _From;    // xyz where the beam starts, w range in metres
float4 _Dir;     // xyz unit direction, w tangent of the half angle
float4 _Right;   // xyz unit right of the lamp, w distance over which the air near the lens fades in
float4 _Tint;    // rgb linear colour times intensity, w density of the air
float4 _Look;    // x steps, y share of drifting structure, z share of light thrown forward, w longest visible way
float4 _Dust;    // x brightness of a mote, y metres per side of the box, z size in metres, w drift in metres per second
CBUFFER_END

// Inverse square like the game's lights, held back close to the lens, zero at the range.
float BeamReach(float dist)
{
    float d2 = max(dist * dist, 0.5);
    float edge = saturate(1 - pow(dist / _From.w, 4));
    return edge * edge / d2;
}

float3 BeamAt(float3 p)
{
    float3 to = p - _From.xyz;
    float along = dot(to, _Dir.xyz);
    if (along <= 0.02) return 0;
    float3 up = cross(_Dir.xyz, _Right.xyz);
    float2 at = float2(dot(to, _Right.xyz), dot(to, up)) / (along * _Dir.w);
    float r2 = dot(at, at);
    if (r2 >= 1) return 0;
    float rim = saturate((1 - r2) * 1.7);
    float3 lens = SAMPLE_TEXTURE2D_LOD(_Lens, sampler_Lens, at * 0.5 + 0.5, 0).rgb;
    return _Tint.rgb * lens * (rim * rim * BeamReach(length(to)) * smoothstep(0, _Right.w, along));
}
#endif
