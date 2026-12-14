// The pause button on the back of the left hand: a teal tile with a cream goo sign on it (the colours of the goo menu).
// _Morph 0 is the pause sign, 1 is the play sign; in between, the four blobs slide over and melt into each other.
// Draw it on a Quad. HandPauseButton.cs sets _Morph.
Shader "ShiftStudio/HandPauseIcon"
{
    Properties
    {
        _TileColor ("Tile (teal)", Color) = (0.231, 0.655, 0.631, 1)
        _GooColor ("Sign (cream)", Color) = (0.835, 0.91, 0.89, 1)
        _Morph ("Pause (0) to play (1)", Float) = 0
        _Goo ("Gooeyness", Range(0.01, 0.3)) = 0.08
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "HandPauseIcon"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TileColor;
                half4 _GooColor;
                float _Morph;
                float _Goo;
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
                float2 p : TEXCOORD0;   // -1 to 1 over the tile
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.p = input.uv * 2 - 1;
                return output;
            }

            // Distance from p to a pill from a to b (negative inside).
            float Pill(float2 p, float2 a, float2 b, float radius)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float along = saturate(dot(pa, ba) / max(dot(ba, ba), 0.0001));
                return length(pa - ba * along) - radius;
            }

            // Union of two shapes that melts them together where they are closer than k.
            float GooUnion(float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / k);
                return lerp(b, a, h) - k * h * (1 - h);
            }

            float RoundedSquare(float2 p, float halfSize, float corner)
            {
                float2 q = abs(p) - halfSize + corner;
                return length(max(q, 0)) + min(max(q.x, q.y), 0) - corner;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.p * 0.8;   // the sign fills most of the tile
                float t = _Morph;           // can go a little past 0 and 1 (the wobble)

                // Four blobs, each sliding to its own place.
                // Pause: a ball on top of a long pill (left), and a long pill on top of a ball (right).
                // Play: balls in the top-left and bottom-left corners melted into a big ball at the tip,
                // and a loose ball tucked into the notch on the left.
                float a = Pill(p, lerp(float2(-0.28, -0.40), float2(-0.16, -0.44), t), lerp(float2(-0.28, -0.02), float2(-0.16, -0.44), t), lerp(0.2, 0.19, t));
                float b = Pill(p, lerp(float2(-0.28,  0.42), float2(-0.25,  0.00), t), lerp(float2(-0.28,  0.42), float2(-0.25,  0.00), t), lerp(0.2, 0.19, t));
                float c = Pill(p, lerp(float2( 0.28,  0.40), float2(-0.16,  0.44), t), lerp(float2( 0.28,  0.02), float2(-0.16,  0.44), t), lerp(0.2, 0.19, t));
                float d = Pill(p, lerp(float2( 0.28, -0.42), float2( 0.26,  0.00), t), lerp(float2( 0.28, -0.42), float2( 0.26,  0.00), t), lerp(0.2, 0.22, t));

                float wobble = 1 + 0.8 * sin(3.14159 * saturate(t));   // a bit gloopier halfway
                float bodyGoo = lerp(_Goo, 0.5, saturate(t) * saturate(t)) * wobble;   // play: wide bridges from the corners to the tip
                float neckGoo = max(_Goo * (1 - saturate(t)) * wobble, 0.001);   // pause: the thin necks between ball and pill
                float body = min(GooUnion(a, d, bodyGoo), GooUnion(c, d, bodyGoo));   // a and c only melt into d, not into each other
                body = lerp(body, max(body, 0.05 - b), saturate(t));   // play: keep a thin gap around the loose ball
                float sign = GooUnion(body, b, neckGoo);
                float tile = RoundedSquare(input.p, 0.96, 0.4);   // the tile itself fills the quad (not scaled)

                float edge = fwidth(p.x) * 1.5;
                float inTile = 1 - smoothstep(-edge, edge, tile);
                float inSign = 1 - smoothstep(-edge, edge, sign);
                half4 colour = lerp(_TileColor, _GooColor, inSign);
                colour.a *= inTile;
                return colour;
            }
            ENDHLSL
        }
    }
}
