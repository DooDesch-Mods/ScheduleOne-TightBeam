// Motes in the beam. The motes stand still in the world and wrap around in a box that travels with the eye, so the
// whole cloud costs one draw call and nothing on the processor.
Shader "TightBeam/Dust"
{
    Properties { _Lens ("Lens", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+60" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off ZTest LEqual Cull Off Blend One One
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BeamLight.hlsl"

            struct A { float3 seed : POSITION; float2 corner : TEXCOORD0; float2 own : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 light : TEXCOORD1; };

            V Vert(A v)
            {
                V o;
                float box = _Dust.y, t = _Time.y;
                float3 eye = _WorldSpaceCameraPos;
                float3 ahead = -UNITY_MATRIX_V[2].xyz;
                float3 mid = eye + ahead * (box * 0.42);
                float3 p = v.seed * box;
                p += float3(sin(v.own.x * 40 + t * 0.31), sin(v.own.y * 40 + t * 0.23) - t * 0.35, cos(v.own.x * 27 + t * 0.27)) * _Dust.w;
                p = mid + (frac((p - mid) / box) - 0.5) * box;

                float3 off = abs(p - mid) / (box * 0.5);
                float edge = saturate((1 - max(off.x, max(off.y, off.z))) * 5);
                float dist = distance(p, eye);
                float3 light = BeamAt(p);

                // A mote closer than the eye can focus on becomes a larger, fainter disc.
                float grain = _Dust.z * (0.6 + 0.8 * v.own.y);
                float blur = 0.0035 * saturate(1 - dist / 0.9);
                float pixel = dist * 2 / (abs(UNITY_MATRIX_P[1][1]) * _ScaledScreenParams.y);
                float size = max(grain + blur, pixel * 0.75);
                float share = grain * grain / (size * size);
                // Flat flakes turn and catch the light for a moment.
                float turn = 0.5 + 0.5 * sin(t * (0.8 + 2.2 * v.own.x) + v.own.y * 63);
                float glint = 0.35 + 2.2 * turn * turn * turn * turn;
                o.light = light * (_Dust.x * share * glint * edge * smoothstep(0.18, 0.4, dist));
                o.uv = v.corner;

                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                p += (right * v.corner.x + up * v.corner.y) * size;
                o.pos = dot(o.light, 1) > 0.0005 ? TransformWorldToHClip(p) : float4(2, 2, 2, 1);
                return o;
            }

            float4 Frag(V i) : SV_Target
            {
                float r = dot(i.uv, i.uv);
                return float4(i.light * saturate((1 - r) * 2.2), 0);
            }
            ENDHLSL
        }
    }
}
