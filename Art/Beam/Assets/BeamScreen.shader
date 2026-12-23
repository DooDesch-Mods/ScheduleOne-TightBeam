// The screen of the held phone: a lamp button, the focus as an arc around it, and what a fault does to the picture.
Shader "TightBeam/Screen"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _State;    // x focus 0 narrow to 1 wide, y light shown 0 to 1, z fault 0 to 1, w brightness
            float4 _Accent;   // rgb linear beam colour, w height of the screen divided by its width
            CBUFFER_END

            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(float3 pos : POSITION, float2 uv : TEXCOORD0)
            {
                V o; o.pos = TransformObjectToHClip(pos); o.uv = uv; return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            float Box(float2 p, float2 b, float r) { float2 q = abs(p) - b + r; return length(max(q, 0)) + min(max(q.x, q.y), 0) - r; }
            float Ink(float d, float px) { return saturate(0.5 - d / px); }

            float4 Frag(V i) : SV_Target
            {
                float2 uv = i.uv;
                float fault = _State.z, tick = floor(_Time.y * 24);
                float band = floor(uv.y * 18);
                float torn = step(1 - fault * 0.55, Hash(float2(band, tick)));
                uv.x += torn * (Hash(float2(tick, band)) - 0.5) * 0.35 * fault;

                float2 p = float2(uv.x - 0.5, (uv.y - 0.5) * _Accent.w);
                float px = max(fwidth(p.y), 0.0005) * 1.2;
                float3 col = lerp(float3(0.004, 0.005, 0.008), float3(0.012, 0.015, 0.022), uv.y);
                float3 lamp = _Accent.rgb / max(max(_Accent.r, _Accent.g), max(_Accent.b, 0.001));
                float on = _State.y;

                // Round button, lit from behind by the lamp.
                float2 c = p - float2(0, 0.05);
                float d = length(c);
                col += lamp * on * 0.10 * exp(-max(d - 0.2, 0) * 7);
                col = lerp(col, lerp(float3(0.03, 0.035, 0.045), lamp * 0.85, on), Ink(d - 0.2, px));

                // Lamp glyph: head, neck, body, switch.
                float3 glyph = lerp(float3(0.35, 0.38, 0.42), float3(0.01, 0.012, 0.016), on);
                float2 g = c;
                float head = max(abs(g.x) - (0.052 + saturate((g.y - 0.02) / 0.05) * 0.022), abs(g.y - 0.055) - 0.035);
                float body = Box(g - float2(0, -0.045), float2(0.036, 0.075), 0.012);
                float lampShape = min(head, body);
                lampShape = max(lampShape, -(length((g - float2(0, -0.02)) * float2(1.3, 0.8)) - 0.014));
                col = lerp(col, glyph, Ink(lampShape, px));

                // Focus arc: a tight beam lights a short piece at the top, a flood nearly the whole ring.
                float ring = abs(d - 0.285) - 0.011;
                float turn = abs(atan2(c.x, c.y)) / 3.14159;
                col = lerp(col, float3(0.03, 0.035, 0.045), Ink(ring, px));
                float open = lerp(0.09, 0.80, _State.x);
                col = lerp(col, lamp * lerp(0.12, 0.9, on), Ink(max(ring, (turn - open) * 0.9), px));

                // Status bar and home bar.
                col = lerp(col, 0.16, Ink(Box(p - float2(0, -_Accent.w * 0.5 + 0.045), float2(0.13, 0.006), 0.006), px));
                float top = _Accent.w * 0.5 - 0.06;
                col = lerp(col, 0.16, Ink(Box(p - float2(-0.36, top), float2(0.055, 0.012), 0.008), px));
                col = lerp(col, 0.16, Ink(Box(p - float2(0.37, top), float2(0.045, 0.018), 0.008), px));

                col += torn * lamp * 0.10 * Hash(floor(uv * float2(90, 180)) + tick);
                col *= 1 - fault * 0.75 * step(0.55, Hash(float2(tick, 3.7)));
                return float4(col * _State.w, 1);
            }
            ENDHLSL
        }
    }
}
