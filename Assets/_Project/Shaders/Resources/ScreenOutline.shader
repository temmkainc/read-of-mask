// The highlight outline, drawn by ScreenOutlines (C#).
// 0 Mask:  each outlined object's pixels -> (colour code * 128 + width * 2, depth, -, 1). Pixels hidden just
//          behind something close in front (the wall a door leaf is set into) are left out, so the line
//          follows the edge that's seen there; pixels hidden behind something further off (a person in
//          front) stay in, so that never gets outlined.
// 1 Rows:  for every pixel, the nearest mask pixel along its row -> (|dx|, colour and width, depth, found)
// 2 Line:  down its column from that, the true distance; within the width it's the line, blended over
//          the picture - unless something well in front of the object covers that spot.
Shader "Hidden/ReadOfMask/ScreenOutline"
{
    Properties
    {
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
    }

    HLSLINCLUDE
    // how far in front of an object something can be and still count as what it's set into
    #define SET_INTO 0.4
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "Mask"
            Blend Off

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
                float sceneDepth = LinearEyeDepth(LOAD_TEXTURE2D_X(_OutlineSceneDepth, uint2(input.positionCS.xy)).r, _ZBufferParams);
                float ownDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float inFront = ownDepth - sceneDepth;      // how far something stands in front of it here
                if (inFront > 0.01 + ownDepth * 0.004 && inFront < SET_INTO)
                    discard;    // inside what it's set into: not part of the shape
                // a sprite's see-through parts aren't part of it either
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
