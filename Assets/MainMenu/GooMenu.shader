// The goopy menu: pills, cards, a ball and the bridges between them melt into each other where they meet (smooth
// union of distance fields), like the Patterns logo animation. Two layers: the teal "back" goo and the cream "front"
// goo (the selected option) on top of it. Then "ink" strokes on top: slider tracks, slider knobs, the underline.
// Driven by GooMenu.cs every frame; positions are in the menu's local units.
Shader "ShiftStudio/GooMenu"
{
    Properties
    {
        _BackColor ("Back goo (teal)", Color) = (0.157, 0.627, 0.596, 1)
        _FrontColor ("Front goo and light ink (cream)", Color) = (0.988, 0.918, 0.8, 1)
        _InkColor ("Dark ink (teal)", Color) = (0.157, 0.627, 0.596, 1)
        _Goo ("Gooeyness of bridges and ball (melt distance)", Range(0.001, 0.4)) = 0.04
        _PillGoo ("Melt between rows (keep below the gap between rows)", Range(0.0005, 0.1)) = 0.006
        _Alpha ("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GooMenu"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_BOXES 10
            #define MAX_BALLS 4
            #define MAX_BRIDGES 16
            #define MAX_INKS 16

            // Set per frame by GooMenu (positions in menu units).
            float4 _Rect;                       // xy = centre of this quad, zw = its size
            float4 _Boxes[MAX_BOXES];           // rounded boxes (pills, cards): x, y = centre, z, w = half size
            float4 _BoxInfo[MAX_BOXES];         // x = corner radius, y = 1 if on the front (cream) layer
            float _BoxCount;
            float4 _Balls[MAX_BALLS];           // x, y = centre, z = radius, w = 1 if on the front layer
            float _BallCount;
            float4 _Bridges[MAX_BRIDGES];       // xy = one end, zw = the other end
            float4 _BridgeInfo[MAX_BRIDGES];    // x = thickness (radius), y = 1 if on the front layer
            float _BridgeCount;
            float4 _Inks[MAX_INKS];             // strokes on top: xy = one end, zw = the other end
            float4 _InkInfo[MAX_INKS];          // x = radius, y = 0 dark ink / 1 light ink, z = opacity
            float _InkCount;
            float4 _Clip;                       // nothing is drawn outside this box: x, y = centre, z, w = half size

            CBUFFER_START(UnityPerMaterial)
                half4 _BackColor;
                half4 _FrontColor;
                half4 _InkColor;
                float _Goo;
                float _PillGoo;
                half _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 menuPos : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.menuPos = _Rect.xy + input.positionOS.xy * _Rect.zw;   // the quad is 1x1, centred
                return output;
            }

            // Smooth union: shapes closer than k melt together with a goopy neck.
            float SmoothMin(float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / k);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            float RoundBox(float2 p, float2 centre, float2 halfSize, float r)
            {
                r = max(0.0, min(r, min(halfSize.x, halfSize.y)));
                float2 q = abs(p - centre) - (halfSize - r);
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            float Segment(float2 p, float2 a, float2 b, float radius)
            {
                float2 pa = p - a, ba = b - a;
                float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-8));
                return length(pa - ba * h) - radius;
            }

            half Coverage(float d)
            {
                float aa = max(fwidth(d), 1e-5);
                return saturate(0.5 - d / aa);
            }

            void Add(inout float back, inout float front, float d, float onFront)
            {
                if (onFront > 0.5) front = SmoothMin(front, d, _Goo);
                else back = SmoothMin(back, d, _Goo);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.menuPos;
                float back = 1e4, front = 1e4;

                int boxes = (int)_BoxCount;
                for (int i = 0; i < MAX_BOXES; i++)
                {
                    if (i >= boxes) break;
                    float4 box = _Boxes[i];
                    if (box.z <= 0.0001 || box.w <= 0.0001) continue;
                    float d = RoundBox(p, box.xy, box.zw, _BoxInfo[i].x);
                    if (_BoxInfo[i].y > 0.5)
                    {
                        front = SmoothMin(front, d, _PillGoo);
                        // Under a cream box: a slightly smaller teal copy, so the teal bridges connect into it.
                        float inset = min(box.z, box.w) * 0.15;
                        back = SmoothMin(back, RoundBox(p, box.xy, box.zw - inset, _BoxInfo[i].x - inset), _PillGoo);
                    }
                    else back = SmoothMin(back, d, _PillGoo);
                }

                int balls = (int)_BallCount;
                for (int j = 0; j < MAX_BALLS; j++)
                {
                    if (j >= balls) break;
                    float4 ball = _Balls[j];
                    if (ball.z <= 0.0001) continue;
                    Add(back, front, length(p - ball.xy) - ball.z, ball.w);
                }

                int bridges = (int)_BridgeCount;
                for (int b = 0; b < MAX_BRIDGES; b++)
                {
                    if (b >= bridges) break;
                    float4 info = _BridgeInfo[b];
                    if (info.x <= 0.0001) continue;
                    Add(back, front, Segment(p, _Bridges[b].xy, _Bridges[b].zw, info.x), info.y);
                }

                half4 colour = half4(_BackColor.rgb, Coverage(back) * _BackColor.a);
                half f = Coverage(front);
                colour.rgb = lerp(colour.rgb, _FrontColor.rgb, f);
                colour.a = max(colour.a, f * _FrontColor.a);

                int inks = (int)_InkCount;
                for (int k = 0; k < MAX_INKS; k++)
                {
                    if (k >= inks) break;
                    float4 info = _InkInfo[k];
                    if (info.x <= 0.0001 || info.z <= 0.0) continue;
                    half c = Coverage(Segment(p, _Inks[k].xy, _Inks[k].zw, info.x)) * info.z;
                    half3 ink = info.y > 0.5 ? _FrontColor.rgb : _InkColor.rgb;
                    colour.rgb = lerp(colour.rgb, ink, c);
                    colour.a = max(colour.a, c);
                }

                colour.a *= _Alpha * Coverage(RoundBox(p, _Clip.xy, _Clip.zw, 0.1));
                return colour;
            }
            ENDHLSL
        }
    }
}
