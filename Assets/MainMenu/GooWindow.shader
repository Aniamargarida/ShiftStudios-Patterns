// The main menu's window: the room shown as a flat video inside a goopy frame (a dark border with blobs melting into
// it), plus the grab bar under it, like a VR app window. Also used for the rings of the tunnel into the room.
// _Mode 0 draws the video inside the opening; _Mode 1 draws the frame and the bar. Driven by MenuWindow.cs; positions
// are in the window's local units, relative to the middle of the opening.
Shader "ShiftStudio/GooWindow"
{
    Properties
    {
        _RoomTex ("Room video", 2D) = "black" {}
        _FrameColor ("Frame", Color) = (0.075, 0.19, 0.22, 1)
        _BarColor ("Grab bar", Color) = (0.16, 0.34, 0.37, 1)
        _Goo ("Gooeyness", Range(0.001, 0.4)) = 0.1
        _Mode ("0 = video, 1 = frame", Float) = 0
        _Alpha ("Opacity", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GooWindow"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest [_ZTest]
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_BLOBS 8

            float4 _Rect;               // xy = this quad's centre relative to the opening's middle, zw = its size
            float4 _Opening;            // x, y = half size of the opening, z = corner radius, w = border thickness
            float4 _Blobs[MAX_BLOBS];   // x, y = centre, z = radius, w = half length (pills lie along x)
            float _BlobCount;
            float4 _Bar;                // x, y = centre, z = half length, w = radius (0 = no bar)

            TEXTURE2D(_RoomTex);
            SAMPLER(sampler_RoomTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _FrameColor;
                half4 _BarColor;
                float _Goo;
                float _Mode;
                half _Alpha;
                float _ZTest;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 pos : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.pos = _Rect.xy + input.positionOS.xy * _Rect.zw;   // the quad is 1x1, centred
                return output;
            }

            float SmoothMin(float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / k);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            float RoundBox(float2 p, float2 halfSize, float r)
            {
                float2 q = abs(p) - (halfSize - r);
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            float Capsule(float2 p, float2 centre, float halfLength, float radius)
            {
                float2 q = p - centre;
                q.x -= clamp(q.x, -halfLength, halfLength);
                return length(q) - radius;
            }

            half Coverage(float d)
            {
                float aa = max(fwidth(d), 1e-5);
                return saturate(0.5 - d / aa);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.pos;
                float open = RoundBox(p, _Opening.xy, _Opening.z);

                if (_Mode < 0.5)
                {
                    // The room, as a flat picture filling the opening (a soft darkening at the edges sells "screen").
                    float2 uv = p / _Opening.xy * 0.5 + 0.5;
                    half3 room = SAMPLE_TEXTURE2D(_RoomTex, sampler_RoomTex, uv).rgb;
                    float edge = saturate(-open / (_Opening.y * 0.35));
                    room *= lerp(0.82, 1.0, edge);
                    return half4(room, Coverage(open) * _Alpha);
                }

                // The frame: a band around the opening with blobs melted into it.
                float border = _Opening.w;
                float outer = RoundBox(p, _Opening.xy + border, _Opening.z + border);
                float frame = max(outer, -open);
                int blobs = (int)_BlobCount;
                for (int i = 0; i < MAX_BLOBS; i++)
                {
                    if (i >= blobs) break;
                    float4 b = _Blobs[i];
                    if (b.z <= 0.0) continue;
                    frame = SmoothMin(frame, Capsule(p, b.xy, b.w, b.z), _Goo);
                }

                half4 colour = half4(_FrameColor.rgb, Coverage(frame) * _FrameColor.a);
                if (_Bar.w > 0.0)
                {
                    half bar = Coverage(Capsule(p, _Bar.xy, _Bar.z, _Bar.w));
                    colour.rgb = lerp(colour.rgb, _BarColor.rgb, bar);
                    colour.a = max(colour.a, bar * _BarColor.a);
                }
                colour.a *= _Alpha;
                return colour;
            }
            ENDHLSL
        }
    }
}
