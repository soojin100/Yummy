Shader "Yummy/ShopHover"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex MaskVertex
            #pragma fragment MaskPixel
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 MaskVertex(float3 p : POSITION) : SV_POSITION {return TransformObjectToHClip(p);}
            half4 MaskPixel() : SV_Target {return 1;}
            ENDHLSL
        }
        Pass
        {
            Cull Off ZTest Always ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment OutlinePixel
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float _Thickness;
            half maskAt(float2 uv){return SAMPLE_TEXTURE2D_X(_BlitTexture,sampler_LinearClamp,uv).r;}
            half4 OutlinePixel(Varyings input) : SV_Target
            {
                float2 uv=input.texcoord;
                float2 stepUV=_Thickness*_BlitTexture_TexelSize.xy;
                half outer=0;
                [unroll] for(int i=0;i<8;i++)
                {
                    float a=i*0.7853981634;
                    outer=max(outer,maskAt(uv+float2(cos(a),sin(a))*stepUV));
                }
                return half4(1,.8,.012,saturate(outer-maskAt(uv)));
            }
            ENDHLSL
        }
    }
}
