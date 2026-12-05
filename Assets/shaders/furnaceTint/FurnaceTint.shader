Shader "Hidden/FurnaceTint"
{
    // Tints the whole screen cold blue or warm red, with an edge glow in the same colour.
    // Driven by FurnaceTint.cs. Use with URP's Full Screen Pass Renderer Feature (Unity 6).
    Properties
    {
        _Cold ("Cold amount", Range(0, 1)) = 0
        _Hot ("Hot amount", Range(0, 1)) = 0

        // Colours are Vectors on purpose: the values you set are used as they are (no gamma conversion).
        _ColdTint ("Cold tint (multiplies the scene)", Vector) = (0.6, 0.8, 1.25, 1)
        _HotTint ("Hot tint (multiplies the scene)", Vector) = (1.25, 0.78, 0.55, 1)
        _ColdEdge ("Cold edge glow", Vector) = (0.25, 0.55, 1, 1)
        _HotEdge ("Hot edge glow", Vector) = (1, 0.22, 0.05, 1)

        _ColdSaturation ("Cold saturation change", Range(-1, 1)) = -0.25
        _HotSaturation ("Hot saturation change", Range(-1, 1)) = 0.15
        _PreserveLuma ("Keep original brightness", Range(0, 1)) = 0.6

        _EdgeStrength ("Edge glow strength", Range(0, 1)) = 0.5
        _EdgeInner ("Edge glow start radius", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "FurnaceTint"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float  _Cold;              // 0..1, only one of cold/hot is above 0 at a time
            float  _Hot;
            float4 _ColdTint;
            float4 _HotTint;
            float4 _ColdEdge;
            float4 _HotEdge;
            float  _ColdSaturation;    // added to saturation (0 = unchanged, -1 = grey)
            float  _HotSaturation;
            float  _PreserveLuma;      // 0 = tint changes brightness, 1 = brightness kept
            float  _EdgeStrength;
            float  _EdgeInner;

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                float3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;

                float amount = max(_Cold, _Hot);
                if (amount < 0.0005)
                    return float4(col, 1.0);   // idle: plain copy

                const float3 lumaWeights = float3(0.2126, 0.7152, 0.0722);

                // 1) Saturation: cold drains colour, heat pushes it.
                float lum = dot(col, lumaWeights);
                float sat = _Cold * _ColdSaturation + _Hot * _HotSaturation;
                col = lerp(lum.xxx, col, max(0.0, 1.0 + sat));

                // 2) Tint: multiply by the tint colour, then restore some of the original brightness.
                float3 mul = lerp(float3(1, 1, 1), _ColdTint.rgb, _Cold)
                           * lerp(float3(1, 1, 1), _HotTint.rgb, _Hot);
                float3 tinted = col * mul;
                float lumBefore = dot(col, lumaWeights);
                float lumAfter  = dot(tinted, lumaWeights);
                tinted *= lerp(1.0, lumBefore / max(lumAfter, 1e-4), _PreserveLuma);
                col = tinted;

                // 3) Edge glow: the screen edges fade towards the cold/hot colour (radius 1 = corners).
                float2 c = uv * 2.0 - 1.0;
                float r = length(c) * 0.70710678;
                float3 edgeColor = (_Cold * _ColdEdge.rgb + _Hot * _HotEdge.rgb) / max(_Cold + _Hot, 1e-4);
                float v = smoothstep(_EdgeInner, 1.0, r) * _EdgeStrength * amount;
                col = lerp(col, edgeColor, saturate(v));

                return float4(max(col, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
