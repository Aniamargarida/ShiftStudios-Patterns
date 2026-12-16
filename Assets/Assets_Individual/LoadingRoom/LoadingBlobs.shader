// The second part of the loading screen: soft, grainy colour blobs drifting around you (on a big sphere around your
// head), and a dark blue floor under your feet (on a quad), so you don't feel like you're floating.
// LoadingIntro.cs sets _T (the time, so the blobs don't jump when the scene changes) and _Alpha (to fade it away).
// ZTest Always: it's drawn no matter what's in front of it, so it can cover the new scene while that fades in.
Shader "ShiftStudio/LoadingBlobs"
{
    Properties
    {
        _BackColor ("Background (dark blue)", Color) = (0.02, 0.04, 0.07, 1)
        _BlobColor ("Blobs (light blue)", Color) = (0.27, 0.38, 0.47, 1)
        _FloorColor ("Floor", Color) = (0.05, 0.09, 0.15, 1)
        _Grain ("Grain", Range(0, 0.2)) = 0.06
        _IsFloor ("Floor (1) or blobs (0)", Float) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
        _T ("Time", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "LoadingBlobs"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BackColor;
                half4 _BlobColor;
                half4 _FloorColor;
                float _Grain;
                float _IsFloor;
                float _Alpha;
                float _T;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;   // blobs: which way you look
                float2 uv : TEXCOORD1;          // floor: where on the quad
                float4 screen : TEXCOORD2;      // for the grain
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                output.uv = input.uv;
                output.screen = ComputeScreenPos(output.positionCS);
                return output;
            }

            // One blob: a soft spot around a direction that slowly wanders around you.
            float Blob(float3 direction, float3 speed, float3 offset, float size)
            {
                float3 centre = normalize(sin(_T * speed + offset) + 0.001);
                float closeness = dot(direction, centre) * 0.5 + 0.5;   // 1 = looking right at it, 0 = behind you
                return pow(closeness, size);
            }

            // Random-looking noise per pixel, different every frame: the film grain.
            float Grain(float2 pixel)
            {
                return frac(sin(dot(pixel + frac(_T * 7.1) * 100.0, float2(12.9898, 78.233))) * 43758.5453) - 0.5;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 pixel = input.screen.xy / input.screen.w * _ScreenParams.xy;
                float grain = Grain(pixel) * _Grain;

                if (_IsFloor > 0.5)
                {
                    // A dark round floor that fades out at its edge.
                    float fromMiddle = length(input.uv - 0.5) * 2.0;
                    float alpha = smoothstep(1.0, 0.55, fromMiddle);
                    return half4(_FloorColor.rgb + grain, alpha * _Alpha);
                }

                float3 direction = normalize(input.direction);
                float light = Blob(direction, float3(0.11, 0.07, 0.13), float3(0.0, 1.0, 2.0), 6.0)
                            + Blob(direction, float3(0.08, 0.12, 0.06), float3(3.0, 0.5, 1.5), 8.0)
                            + Blob(direction, float3(0.05, 0.09, 0.10), float3(1.5, 4.0, 0.2), 5.0) * 0.7;
                float dark = Blob(direction, float3(0.09, 0.05, 0.07), float3(2.5, 2.0, 4.0), 4.0);   // a darker patch
                float amount = saturate(light * 0.8 - dark * 0.5);
                half3 colour = lerp(_BackColor.rgb, _BlobColor.rgb, amount) + grain;
                return half4(colour, _Alpha);
            }
            ENDHLSL
        }
    }
}
