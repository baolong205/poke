Shader "PokeMaster/PokedexVFX"
{
    Properties
    {
        _BaseMap ("Base Texture", 2D) = "white" {}
        _MaskMap ("Mask Texture", 2D) = "white" {}
        _BaseColor ("Tint Color", Color) = (1, 1, 1, 1)
        _Intensity ("Emissive Intensity", Float) = 1.6
        _UseMask ("Use Mask Texture", Float) = 0
        _IsAdditive ("Is Additive Blend", Float) = 1
        _PanSpeed ("UV Pan Speed (XY)", Vector) = (0, 0, 0, 0)
        _UVScale ("UV Scale (XY)", Vector) = (1, 1, 0, 0)
        _IsSprite ("Is Sprite", Float) = 1
        _SubTiles ("SubUV Tiles XY", Vector) = (1, 1, 0, 0)
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+10"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "PokedexVFXPass"
            Tags { "LightMode" = "UniversalForward" }

            // Preserve RenderTexture destination alpha = 1 so VFX NEVER punch holes in PokéDex UI!
            Blend [_SrcBlend] [_DstBlend], Zero One
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MaskMap);
            SAMPLER(sampler_MaskMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _MaskMap_ST;
                half4 _BaseColor;
                half _Intensity;
                half _UseMask;
                half _IsAdditive;
                float4 _PanSpeed;
                float4 _UVScale;
                half _IsSprite;
                float4 _SubTiles;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uvBase : TEXCOORD0;
                float2 uvMask : TEXCOORD1;
                float2 uvRaw : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                float2 scaledUv = IN.uv * _UVScale.xy;
                OUT.uvBase = scaledUv + _PanSpeed.xy * _Time.y;
                float2 tiles = max(_SubTiles.xy, float2(1.0, 1.0));
                OUT.uvMask = (_IsSprite > 0.5h && (tiles.x > 1.01 || tiles.y > 1.01)) ? frac(IN.uv * tiles) : IN.uv;
                OUT.uvRaw = IN.uv;
                OUT.color = IN.color * _BaseColor;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uvBase);
                // Convert URP Linear samples back to UE3 Mobile Gamma space for accurate threshold & mask luminance
                half3 baseGamma = pow(max(baseTex.rgb, 0.0001h), 0.4545h);
                half baseLumGamma = max(baseGamma.r, max(baseGamma.g, baseGamma.b));

                // Mask texture (UE3 mobile ETC1 masks encode opacity in Gamma luminance, alpha = 1)
                half maskVal = 1.0h;
                if (_UseMask > 0.5h)
                {
                    half4 mTex = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, IN.uvMask);
                    half3 mGamma = pow(max(mTex.rgb, 0.0001h), 0.4545h);
                    half mLumGamma = max(mGamma.r, max(mGamma.g, mGamma.b));
                    maskVal = saturate(smoothstep(0.06h, 0.72h, mLumGamma) * mTex.a);
                }

                // Feather outer 8% of each 2D sprite (or SubUV tile) so quad borders never show as hard squares
                half edgeFade = 1.0h;
                if (_IsSprite > 0.5h)
                {
                    float2 tiles = max(_SubTiles.xy, float2(1.0, 1.0));
                    float2 tileUv = frac(IN.uvRaw * tiles);
                    float2 edgeDist = min(tileUv, 1.0 - tileUv);
                    edgeFade = smoothstep(0.0h, 0.08h, min(edgeDist.x, edgeDist.y));
                }

                // Lift dark-authored UE3 Mobile Gamma textures cleanly in URP Linear space while boosting pure chroma saturation
                // so additive rainbow/elemental rings (glow_00159, keleiseliya_glow01) stay rich & vivid instead of washing out to white
                half baseMaxLin = max(baseTex.r, max(baseTex.g, baseTex.b));
                half lumLift = (baseMaxLin > 0.001h) ? min(pow(baseMaxLin, -0.34h), 2.6h) : 1.0h;
                half3 liftedRgb = baseTex.rgb * lumLift;
                half avgCh = (liftedRgb.r + liftedRgb.g + liftedRgb.b) * 0.3333h;
                liftedRgb = max(lerp(half3(avgCh, avgCh, avgCh), liftedRgb, 1.32h), 0.0h);
                half3 rgb = liftedRgb * IN.color.rgb * _Intensity;
                half alpha;
                if (_IsAdditive > 0.5h)
                {
                    // Cut only true ETC1 black noise (<= 15/255 sRGB) without crushing glow textures like keleiseliya_glow01/glow_00159
                    half noiseCut = smoothstep(0.055h, 0.20h, baseLumGamma);
                    alpha = saturate(baseTex.a * noiseCut * maskVal * edgeFade * IN.color.a);
                }
                else
                {
                    half lumWeight = (baseTex.a > 0.98h) ? smoothstep(0.055h, 0.34h, baseLumGamma) : baseTex.a;
                    alpha = saturate(lumWeight * maskVal * edgeFade * IN.color.a);
                }

                if (alpha <= 0.004h)
                    discard;

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
