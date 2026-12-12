// The paying interaction's sprites (PaymentBoard): plain unlit sprites drawn over the whole
// scene, whatever stands between the camera and the counter. _Fade fades the lot in and out.
// Only what lies on the table is drawn (_PaymentTable, in the board's space): hands and money
// waiting beyond its edge don't hang in the air while the camera is on its way.
Shader "Hidden/ReadOfMask/PaymentSprite"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _Fade ("Fade", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float _Fade;
            float4x4 _PaymentBoard;     // world -> the board's space
            float4 _PaymentTable;       // the table there: min x, min y, max x, max y

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 onBoard : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.onBoard = mul(_PaymentBoard, float4(TransformObjectToWorld(input.positionOS.xyz), 1.0)).xy;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 inside = min(input.onBoard - _PaymentTable.xy, _PaymentTable.zw - input.onBoard);
                clip(min(inside.x, inside.y));
                half4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                colour.a *= _Fade;
                return colour;
            }
            ENDHLSL
        }
    }
}
