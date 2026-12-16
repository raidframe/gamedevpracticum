Shader "Computer Repair Kiosk/Opaque Pixelation"
{
    Properties
    {
        _PixelRows ("Short-edge resolution", Range(360, 1440)) = 576
        _Strength ("Strength", Range(0, 1)) = 0.48
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Opaque Pixelation"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _PixelRows;
                float _Strength;
            CBUFFER_END

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 resolution = _CameraOpaqueTexture_TexelSize.zw;
                float scale = min(1.0, _PixelRows / min(resolution.x, resolution.y));
                float2 grid = max(1.0, floor(resolution * scale));
                float2 cellCenter = (floor(uv * grid) + 0.5) / grid;
                half3 original = SampleSceneColor(uv);
                half3 pixelated = SampleSceneColor(cellCenter);
                return half4(lerp(original, pixelated, _Strength), 1.0);
            }
            ENDHLSL
        }
    }
}