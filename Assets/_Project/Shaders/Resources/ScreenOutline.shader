// The highlight outline, drawn by ScreenOutlines (C#).
// 0 MaskDepth: the outlined objects' nearest surface, into the mask's own depth buffer
// 1 Mask:  each outlined object's whole shape, with the depth of its nearest surface
//          -> (colour code * 128 + width * 2, depth, -, 1). Nothing in front cuts into it.
// 2 Rows:  for every pixel, the nearest mask pixel along its row -> (|dx|, colour and width, depth, found)
// 3 Line:  down its column from that, the true distance; within the width it's the line, blended over
//          the picture - unless something well in front of the object (a person) covers that spot.
Shader "Hidden/ReadOfMask/ScreenOutline"
{
    Properties
    {
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
    }

    HLSLINCLUDE
    // something this far in front of an object hides its line (a person in front of a door); anything
    // nearer (the frame round it, the wall it's in) doesn't
    #define SET_INTO 0.4
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "MaskDepth"
            Blend Off
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_X_FLOAT(_OutlineSceneDepth);
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _OutlineCode;
            float _OutlineWidthPx;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // only the outlined objects' nearest surface, so their own parts never hide each other below
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a - 0.5);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Mask"
            Blend Off
            ZWrite Off ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_X_FLOAT(_OutlineSceneDepth);
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _OutlineCode;
            float _OutlineWidthPx;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float ownDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                // a sprite's see-through parts aren't part of it
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a - 0.5);
                return float4(_OutlineCode * 128.0 + round(_OutlineWidthPx * 2.0), ownDepth, 0, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Rows"
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _OutlineReach;
            float4 _OutlineSize;

            float4 Frag(Varyings input) : SV_Target
            {
                int2 pixel = int2(input.positionCS.xy);
                int width = int(_OutlineSize.x);
                int reach = int(_OutlineReach);
                float best = 1e4;
                float4 found = 0;
                [loop]
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int x = pixel.x + dx;
                    if (x < 0 || x >= width)
                        continue;
                    float4 s = LOAD_TEXTURE2D_X(_BlitTexture, int2(x, pixel.y));
                    if (s.a > 0.5 && abs(dx) < best)
                    {
                        best = abs(dx);
                        found = s;
                    }
                }
                return best < 1e4 ? float4(best, found.x, found.y, 1) : float4(0, 0, 0, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Line"
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D_X_FLOAT(_OutlineSceneDepth);
            float _OutlineReach;
            float4 _OutlineSize;

            float3 Decode(float code)
            {
                float r = floor(code / 128.0);
                float g = floor(fmod(code, 128.0) / 8.0);
                float b = fmod(code, 8.0);
                return float3(r / 15.0, g / 15.0, b / 7.0);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                int2 pixel = int2(input.positionCS.xy);
                float4 here = LOAD_TEXTURE2D_X(_BlitTexture, pixel);
                if (here.a > 0.5 && here.x < 0.5)
                    discard;    // the object itself: left as it is

                int height = int(_OutlineSize.y);
                int reach = int(_OutlineReach);
                float best = 1e4;
                float lineWidth = 0;
                float code = 0;
                float depth = 0;
                [loop]
                for (int dy = -reach; dy <= reach; dy++)
                {
                    int y = pixel.y + dy;
                    if (y < 0 || y >= height)
                        continue;
                    float4 s = LOAD_TEXTURE2D_X(_BlitTexture, int2(pixel.x, y));
                    if (s.a < 0.5)
                        continue;
                    float packed = round(s.y);
                    float w = fmod(packed, 128.0) * 0.5;
                    float d = length(float2(s.x, dy));
                    if (d < best && d <= w + 0.5)
                    {
                        best = d;
                        lineWidth = w;
                        code = floor(packed / 128.0);
                        depth = s.z;
                    }
                }

                float alpha = saturate(lineWidth + 0.5 - best);
                if (alpha <= 0)
                    discard;

                // something well in front of the object covers this spot: the line goes behind it
                float sceneDepth = LinearEyeDepth(LOAD_TEXTURE2D_X(_OutlineSceneDepth, pixel).r, _ZBufferParams);
                if (depth - sceneDepth > SET_INTO)
                    discard;

                return float4(Decode(code), alpha);
            }
            ENDHLSL
        }
    }
}
