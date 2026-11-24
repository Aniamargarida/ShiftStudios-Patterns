// Little flat discs lying on the object's surface ("shrink-wrapped") that melt into each other like 2D blobs, drawn
// by ray marching inside a box. Each disc has a bright side and a dark side, with the dark side pointing towards the
// object; the dark side breaks up into grainy noise and dissolves, with a few grains scattering just past the edge.
// Moving discs leave jagged bolt trails (sent as extra short segments). Driven by OCDMergeBalls.cs every frame.
// For speed, each pixel first checks which discs its view ray can touch and only works with those.
Shader "ShiftStudio/MergeBalls"
{
    Properties
    {
        _Smooth ("Merge Smoothness (m)", Range(0.0005, 0.05)) = 0.004
        _GrainDensity ("Grain Fineness (grains per m)", Range(100, 8000)) = 3000
        _Halo ("Grain Scatter Outside (m)", Range(0, 0.02)) = 0.002
        _HaloAmount ("Grain Scatter Amount", Range(0, 1)) = 0.35
        _DarkTint ("Dark Side Colour Strength", Range(0, 1)) = 0.3
        _Brightness ("Bright Side Brightness", Range(0.5, 2)) = 1.0
        _FadeStart ("Dissolve Starts (0 dark edge .. 1 bright edge)", Range(0, 1)) = 0.18
        _FadeEnd ("Dissolve Ends", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "MergeBalls"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front          // draw the inside of the box, so it still works if the camera is inside it
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_BALLS 128

            // Set per frame by OCDMergeBalls.
            float4 _BallA[MAX_BALLS];       // xyz = head position (world), w = radius
            float4 _BallB[MAX_BALLS];       // xyz = tail position (world, for the motion smear), w = opacity
            float4 _BallN[MAX_BALLS];       // xyz = surface normal the disc lies along, w = half thickness
            float4 _BallG[MAX_BALLS];       // xyz = direction (in the disc) its dark side points to
            float4 _BallColor[MAX_BALLS];
            float _BallCount;

            CBUFFER_START(UnityPerMaterial)
                float _Smooth;
                float _GrainDensity;
                float _Halo;
                float _HaloAmount;
                float _DarkTint;
                float _Brightness;
                float _FadeStart;
                float _FadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            // A flat disc (or, when moving, a flat stadium-shaped smear) lying in the plane through its head.
            // Also returns where on the disc the point is, from -1 (dark edge) to 1 (bright edge).
            float Disc(float3 p, int i, out float across)
            {
                float3 a = _BallA[i].xyz;
                float r = _BallA[i].w;
                float3 n = _BallN[i].xyz;
                float halfThickness = _BallN[i].w;
                float height = dot(p - a, n);
                float3 inPlane = p - n * height;
                float3 b = _BallB[i].xyz;
                b -= n * dot(b - a, n);
                float3 ab = b - a;
                float h = saturate(dot(inPlane - a, ab) / max(dot(ab, ab), 1e-10));
                float3 fromAxis = inPlane - (a + ab * h);
                float flat = length(fromAxis) - r;
                across = -dot(fromAxis, _BallG[i].xyz) / max(r, 1e-5);
                float2 w = float2(flat, abs(height) - halfThickness);
                return min(max(w.x, w.y), 0.0) + length(max(w, 0.0));
            }

            float DiscDistance(float3 p, int i)
            {
                float unused;
                return Disc(p, i, unused);
            }

            // Smooth union: shapes closer than k melt into each other.
            float SmoothMin(float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / k);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            bool InMask(uint4 mask, int i)
            {
                uint word = i < 64 ? (i < 32 ? mask.x : mask.y) : (i < 96 ? mask.z : mask.w);
                return (word >> (i & 31)) & 1u;
            }

            float Scene(float3 p, uint4 mask)
            {
                float d = 1e5;
                int count = (int)_BallCount;
                for (int i = 0; i < MAX_BALLS; i++)
                {
                    if (i >= count) break;
                    if (!InMask(mask, i)) continue;
                    d = SmoothMin(d, DiscDistance(p, i), _Smooth);
                }
                return d;
            }

            // Colour, opacity and bright/dark position blended from the nearest discs, so merged discs mix together.
            float3 DiscColour(float3 p, uint4 mask, out float opacity, out float facing)
            {
                float3 colour = 0;
                float weights = 0, o = 0, f = 0;
                int count = (int)_BallCount;
                float sharp = 3.0 / max(_Smooth, 1e-4);
                for (int i = 0; i < MAX_BALLS; i++)
                {
                    if (i >= count) break;
                    if (!InMask(mask, i)) continue;
                    float across;
                    float d = Disc(p, i, across);
                    float w = exp(-max(d, 0.0) * sharp) + 1e-6;
                    colour += _BallColor[i].rgb * w;
                    o += _BallB[i].w * w;
                    f += saturate(0.5 + 0.5 * across) * w;
                    weights += w;
                }
                opacity = o / weights;
                facing = f / weights;
                return colour / weights;
            }

            // Grain: a random value per tiny cell in world space (the same for both eyes in VR).
            float Grain(float3 p)
            {
                float3 c = floor(p * _GrainDensity);
                c = frac(c * 0.3183099 + 0.1);
                c *= 17.0;
                return frac(c.x * c.y * c.z * (c.x + c.y + c.z));
            }

            float3 Shade(float3 colour, float facing)
            {
                float3 dark = colour * _DarkTint;
                float3 bright = colour * _Brightness;
                return lerp(dark, bright, smoothstep(0.05, 0.85, facing));
            }

            float DepthOf(float3 p)
            {
                float4 clip = TransformWorldToHClip(p);
                float z = clip.z / clip.w;
                #if !UNITY_REVERSED_Z
                    z = z * 0.5 + 0.5;
                #endif
                return z;
            }

            half4 frag(Varyings input, out float depth : SV_Depth) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 ro = GetCameraPositionWS();
                float3 rd = normalize(input.positionWS - ro);

                // Which discs can this ray touch at all? Only those are used below.
                uint4 mask = 0;
                float tNear = 1e9, tFar = -1e9;
                int count = (int)_BallCount;
                for (int i = 0; i < MAX_BALLS; i++)
                {
                    if (i >= count) break;
                    float3 a = _BallA[i].xyz, b = _BallB[i].xyz;
                    float3 centre = (a + b) * 0.5;
                    float radius = _BallA[i].w + length(a - b) * 0.5 + _BallN[i].w + _Smooth + _Halo;
                    float3 oc = ro - centre;
                    float bq = dot(oc, rd);
                    float h = bq * bq - (dot(oc, oc) - radius * radius);
                    if (h <= 0) continue;
                    float s = sqrt(h);
                    float t1 = -bq + s;
                    if (t1 <= 0) continue;
                    tNear = min(tNear, -bq - s);
                    tFar = max(tFar, t1);
                    uint bit = 1u << (i & 31);
                    if (i < 32) mask.x |= bit; else if (i < 64) mask.y |= bit; else if (i < 96) mask.z |= bit; else mask.w |= bit;
                }
                if (all(mask == 0)) { clip(-1); depth = 0; return 0; }

                float t = max(tNear, 0.0), tEnd = tFar;
                float closest = 1e5, tClosest = t;
                bool hit = false;
                [loop] for (int s = 0; s < 96; s++)
                {
                    float3 p = ro + rd * t;
                    float d = Scene(p, mask);
                    if (d < closest) { closest = d; tClosest = t; }
                    if (d < 0.00005) { hit = true; break; }
                    t += max(d * 0.9, 0.00004);
                    if (t > tEnd) break;
                }

                if (hit)
                {
                    float3 p = ro + rd * t;
                    float opacity, facing;
                    float3 colour = DiscColour(p, mask, opacity, facing);
                    // The dark edge breaks up into grain and dissolves.
                    float alpha = smoothstep(_FadeEnd, _FadeStart, facing) * opacity;
                    clip(alpha - Grain(p) - 1e-4);
                    depth = DepthOf(p);
                    return half4(Shade(colour, facing), 1);
                }

                // Just missed a disc: a sparse scatter of grains around it, mostly by the dark edge.
                if (closest < _Halo && closest > 0)
                {
                    float3 p = ro + rd * tClosest;
                    float opacity, facing;
                    float3 colour = DiscColour(p, mask, opacity, facing);
                    float chance = pow(1.0 - closest / _Halo, 2.0) * _HaloAmount * opacity * lerp(1.0, 0.35, facing);
                    clip(chance - Grain(p) - 1e-4);
                    depth = DepthOf(p);
                    return half4(Shade(colour, facing * 0.6), 1);
                }

                clip(-1);
                depth = 0;
                return 0;
            }
            ENDHLSL
        }
    }
}
