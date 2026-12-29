Shader "Yummy/Rice Shop Wrapped Toon"
{
    Properties
    {
        [Header(Surface)]
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.4

        [Header(Wrapped Lighting)]
        _Wrap ("Light Wrap", Range(0,2)) = 0.35
        _WrapNormalization ("Wrap Normalization", Range(0,1)) = 0.22
        _GradientStart ("Gradient Start", Range(0,1)) = 0.31
        _GradientEnd ("Gradient End", Range(0,1)) = 0.64
        _LightTint ("Light Side Color", Color) = (1,0.985,0.96,1)
        _ShadowTint ("Shadow Tint", Color) = (0.68,0.74,0.91,1)
        _ShadowStrength ("Shadow Strength", Range(0,1)) = 0.88
        _IgnoreIndirect ("Ignore Indirect Shadow Color", Range(0,1)) = 0.6

        [Header(Highlights)]
        _HighlightStrength ("Highlight Strength", Range(0,1)) = 0.12
        _RimColor ("Rim Color", Color) = (0.96,0.95,1,1)
        _RimStrength ("Rim Strength", Range(0,1)) = 0.09
        _RimPower ("Rim Power", Range(1,8)) = 3.5

        [Header(Outline)]
        _OutlineWidth ("Outline Width (Pixels)", Range(0,8)) = 1.35
        _OutlineColor ("Outline Color", Color) = (0.14,0.105,0.18,1)
        _OutlineBlend ("Base Color Influence", Range(0,1)) = 0.42
        _OutlineRadial ("Split Normal Smoothing", Range(0,1)) = 1

        [HideInInspector] _Cutoff ("Cutoff", Float) = 0.5
        [HideInInspector] _Color ("Legacy Color", Color) = (1,1,1,1)
        [HideInInspector] _MainTex ("Legacy Map", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _LightTint, _ShadowTint, _RimColor, _OutlineColor, _Color;
            half _Smoothness, _Wrap, _WrapNormalization, _GradientStart, _GradientEnd;
            half _ShadowStrength, _IgnoreIndirect, _HighlightStrength, _RimStrength, _RimPower;
            half _OutlineWidth, _OutlineBlend, _OutlineRadial, _Cutoff;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "WrappedToon"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ToonVertex
            #pragma fragment ToonFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // 씬 설정은 카메라 렌더링 중에만 적용하고 머티리얼 원본은 유지한다.
            half _YummyLightingWeight;
            half4 _YummyShadowTint, _YummyLightTint, _YummyRimColor;
            half4 _YummyBand, _YummyTone, _YummyShine;

            half4 WrappedSettings()
            {
                return lerp(half4(_Wrap, _WrapNormalization, _GradientStart, _GradientEnd),
                            _YummyBand, _YummyLightingWeight);
            }

            struct ToonInput
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ToonData
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
                half3 vertexLight : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            ToonData ToonVertex(ToonInput v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                ToonData o = (ToonData)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(pos.positionCS.z);
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    o.vertexLight = VertexLighting(o.positionWS, o.normalWS);
                #endif
                return o;
            }

            // 역광 쪽까지 빛을 감싸고 명암 경계의 폭은 따로 조절한다.
            half WrappedBand(half cosine)
            {
                half4 band = WrappedSettings();
                half wrapped = saturate((cosine + band.x) / (1.0h + band.x));
                return smoothstep(band.z, max(band.z + 0.001h, band.w), wrapped);
            }

            half3 ExtraLight(Light source, half3 normal)
            {
                half band = WrappedBand(dot(normal, source.direction));
                return source.color * (band * source.distanceAttenuation * source.shadowAttenuation);
            }

            half4 ToonFragment(ToonData i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 n = NormalizeNormalPerPixel(i.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = float4(inputData.normalizedScreenSpaceUV, 0, 1);
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                Light key = GetMainLight(shadowCoord);
                half lit = WrappedBand(dot(n, key.direction)) * key.shadowAttenuation * key.distanceAttenuation;
                half weight = _YummyLightingWeight;
                half4 band = WrappedSettings();
                half4 tone = lerp(half4(_ShadowStrength, _IgnoreIndirect, 1, 1), _YummyTone, weight);
                half3 shine = lerp(half3(_HighlightStrength, _RimStrength, _RimPower), _YummyShine.xyz, weight);
                half normalization = lerp(1.0h, rcp(1.0h + band.x), band.y);
                half3 indirect = saturate(SampleSH(n));
                half3 shade = lerp(_ShadowTint.rgb, _YummyShadowTint.rgb, weight) * lerp(indirect, half3(1,1,1), tone.y);
                half3 sun = key.color * lerp(_LightTint.rgb, _YummyLightTint.rgb, weight) * normalization + indirect * 0.12h;
                half3 lighting = lerp(shade, sun, lerp(1.0h, lit, tone.x));

                half3 extra = i.vertexLight;
                #if defined(_ADDITIONAL_LIGHTS)
                    #if USE_CLUSTER_LIGHT_LOOP
                        UNITY_LOOP for (uint k = 0; k < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); k++)
                        {
                            Light source = GetAdditionalLight(k, i.positionWS, half4(1,1,1,1));
                            extra += ExtraLight(source, n);
                        }
                    #endif
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light source = GetAdditionalLight(lightIndex, i.positionWS, half4(1,1,1,1));
                        extra += ExtraLight(source, n);
                    LIGHT_LOOP_END
                #endif
                lighting += extra * normalization;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    lighting *= GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV).indirectAmbientOcclusion;
                #endif

                // 하이라이트를 좁은 띠로 제한해 흰 떡과 나무 가구의 바탕색을 유지한다.
                half ndh = saturate(dot(n, SafeNormalize(v + key.direction)));
                half spec = smoothstep(0.945h, 0.993h, ndh) * _Smoothness * shine.x * lit;
                half rim = pow(saturate(1.0h - dot(n, v)), shine.z) * shine.y;
                half3 rimTint = lerp(_RimColor.rgb, _YummyRimColor.rgb, weight);
                half3 color = base * lighting + key.color * spec + rimTint * rim * (0.25h + 0.75h * lit);
                color = max(0.0h, (color - 0.18h) * tone.w + 0.18h) * tone.z;
                return half4(MixFog(color, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="YummyOutline" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            float _YummyOutlineScale;
            half4 _YummyOutlineTint;

            struct OutlineInput
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct OutlineData
            {
                float4 positionCS : SV_POSITION;
                half fog : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            OutlineData OutlineVertex(OutlineInput v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                OutlineData o = (OutlineData)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 clipPos = TransformObjectToHClip(v.positionOS.xyz);
                // 큐브의 같은 모서리에 속하는 정점들이 한 방향으로 움직이도록 한다.
                float3 radial = SafeNormalize(v.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(lerp(v.normalOS, radial, _OutlineRadial));
                float3 viewNormal = TransformWorldToViewDir(normal, false);
                float2 dir = mul((float2x2)UNITY_MATRIX_P, viewNormal.xy) * _ScaledScreenParams.xy;
                dir *= rsqrt(max(dot(dir, dir), 0.00001));
                clipPos.xy += dir * (2.0 * _OutlineWidth * _YummyOutlineScale) * clipPos.w / _ScaledScreenParams.xy;
                o.positionCS = clipPos;
                o.fog = ComputeFogFactor(clipPos.z);
                return o;
            }

            half4 OutlineFragment(OutlineData i) : SV_Target
            {
                clip(_OutlineWidth * _YummyOutlineScale - 0.001);
                half3 ink = lerp(_OutlineColor.rgb, _BaseColor.rgb * 0.115h, _OutlineBlend);
                return half4(MixFog(ink * _YummyOutlineTint.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}
