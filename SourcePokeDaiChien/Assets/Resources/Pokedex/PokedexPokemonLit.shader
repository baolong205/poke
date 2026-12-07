Shader "PokeMaster/PokedexPokemonLit"
{
    Properties
    {
        _BaseMap ("Base Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.35
        _AlphaClip ("Alpha Clip", Float) = 0
        _RimPower ("Rim Power", Float) = 3.2
        _RimStrength ("Rim Strength", Float) = 0.16
        _RimColor ("Rim Color", Color) = (0.72, 0.90, 1.0, 1.0)
        _GroundGlowColor ("Ground Fire Bounce Color", Color) = (0, 0, 0, 0)
        _GroundGlowStrength ("Ground Fire Bounce Strength", Float) = 0.0
        _SrcBlend ("Src Blend", Float) = 1
        _DstBlend ("Dst Blend", Float) = 0
        _ZWrite ("ZWrite", Float) = 1
        _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "PokedexPokemonForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend], Zero One
            Cull [_Cull]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Cutoff;
                half _AlphaClip;
                half _RimPower;
                half _RimStrength;
                half4 _RimColor;
                half4 _GroundGlowColor;
                half _GroundGlowStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = NormalizeNormalPerVertex(nrmInputs.normalWS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;

                #ifdef _ALPHATEST_ON
                    clip(tex.a - _Cutoff);
                #endif

                float3 n = normalize(IN.normalWS) * (facing >= 0 ? 1.0 : -1.0);
                float3 v = normalize(IN.viewDirWS);

                // True-to-original character shading: subtle Half-Lambert wrap around 1.0 so blacks stay deep and colors stay vivid
                Light mainLight = GetMainLight();
                half ndl = dot(n, mainLight.direction);
                half halfLambert = saturate(ndl * 0.5h + 0.5h);
                half shade = lerp(0.86h, 1.06h, halfLambert);

                // Subtle cool fill + authentic UE3 RimLight (HO_Base_Mat_2S_RimLight / HO_Base_Mat_2S_RimLight_Red for Dynamax/Overlord/Synergy!)
                half fill1 = saturate(dot(n, normalize(float3(0.55, 0.35, -0.75))) * 0.5h + 0.5h) * 0.08h;
                half ndv = saturate(dot(n, v));
                half fresnel = pow(1.0h - ndv, _RimPower);
                half specialRimBlend = saturate((_RimStrength - 0.20h) * 1.60h);
                half3 rimBase = lerp(tex.rgb, max(tex.rgb, half3(0.92h, 0.92h, 0.92h)), specialRimBlend);
                half3 rimTerm = rimBase * _RimColor.rgb * (fresnel * _RimStrength);

                // Upward fiery bounce light on underside of feet, legs, fists & wings from blazing Dynamax/Overlord ground fire
                half downBounce = saturate(-n.y * 0.85h + 0.20h) * _GroundGlowStrength;
                half3 groundBounce = max(tex.rgb, half3(0.32h, 0.32h, 0.32h)) * _GroundGlowColor.rgb * downBounce;

                half3 litColor = tex.rgb * (mainLight.color * shade + half3(fill1, fill1, fill1 * 1.08h));
                half3 finalRgb = litColor + rimTerm + groundBounce;
                return half4(finalRgb, tex.a);
            }
            ENDHLSL
        }
    }
}
