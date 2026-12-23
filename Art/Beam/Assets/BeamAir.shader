// The cone of light in the air. Drawn on the back of a cone mesh, so it covers the picture from inside the beam too.
Shader "TightBeam/Air"
{
    Properties { _Lens ("Lens", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off ZTest Always Cull Front Blend One One
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "BeamLight.hlsl"

            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };

            // The mesh is a cone of length 1 and radius 1 along +Z with its tip at the origin.
            V Vert(float3 pos : POSITION)
            {
                V o;
                float reach = min(_From.w, _Look.w);
                float3 up = cross(_Dir.xyz, _Right.xyz);
                float2 side = pos.xy * (reach * _Dir.w * 1.06 + 0.02);
                o.world = _From.xyz + _Dir.xyz * (pos.z * reach - 0.02) + _Right.xyz * side.x + up * side.y;
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }

            float Drift(float3 p)
            {
                float t = _Time.y;
                float a = sin(p.x * 2.1 + t * 0.21 + sin(p.y * 1.7 - t * 0.13)) * sin(p.z * 1.9 - t * 0.17 + sin(p.x * 1.3));
                float b = sin(p.y * 4.3 + t * 0.19 + p.x) * sin(p.z * 3.7 + p.y * 1.1 - t * 0.23);
                return 0.5 + 0.33 * a + 0.17 * b;
            }

            float4 Frag(V i) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos;
                float3 way = i.world - eye;
                float far = length(way);
                way /= far;

                float2 uv = i.pos.xy / _ScaledScreenParams.xy;
                float depth = SampleSceneDepth(uv);
#if !UNITY_REVERSED_Z
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
#endif
                far = min(far, distance(ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP), eye));

                // Where the ray enters the cone; 0 when the eye is inside it.
                float cos2 = 1 / (1 + _Dir.w * _Dir.w);
                float3 co = eye - _From.xyz;
                float dv = dot(way, _Dir.xyz), dc = dot(co, _Dir.xyz);
                float near = 0;
                bool inside = dc > 0 && dc * dc > cos2 * dot(co, co);
                if (!inside)
                {
                    float a = dv * dv - cos2, b = dv * dc - dot(way, co) * cos2, c = dc * dc - dot(co, co) * cos2;
                    float h = b * b - a * c;
                    if (h > 0)
                    {
                        h = sqrt(h);
                        float t0 = (-b - h) / a, t1 = (-b + h) / a;
                        if (t0 > t1) { float s = t0; t0 = t1; t1 = s; }
                        if (t0 > 0 && dc + t0 * dv > 0) near = t0;
                        else if (t1 > 0 && dc + t1 * dv > 0) near = t1;
                    }
                }
                if (far <= near) return 0;

                int steps = (int)_Look.x;
                float2 q = floor(i.pos.xy);
                float n = frac(52.9829189 * frac(dot(q + 5.588238 * (_Time.y * 60 % 64), float2(0.06711056, 0.00583715))));
                float len = far - near;
                float3 sum = 0;
                float last = 0;
                for (int s = 0; s < steps; s++)
                {
                    float k = (s + n) / steps;
                    // From inside, most of the light sits close to the lens.
                    float at = (inside ? k * k : k) * len;
                    float3 p = eye + way * (near + at);
                    sum += BeamAt(p) * ((at - last) * lerp(1, 2 * Drift(p), _Look.y));
                    last = at;
                }
                // Dust throws light mostly onwards: a beam looks strongest to the one it points at.
                float toward = saturate(-dv);
                float phase = 0.7 + _Look.z * toward * toward * toward;
                return float4(sum * (_Tint.w * phase), 0);
            }
            ENDHLSL
        }
    }
}
