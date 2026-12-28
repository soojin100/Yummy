Shader "Yummy/PlacementGhost"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,0.4)
        _Grid ("Grid", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Tint;
            float _Grid;
            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float3 normal : TEXCOORD0;
                float3 viewDir : TEXCOORD1;
            };
            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.viewDir = WorldSpaceViewDir(v.vertex);
                o.color = v.color;
                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                if (_Grid > 0.5) return i.color;
                float3 n = normalize(i.normal);
                float rim = 1 - saturate(dot(n, normalize(i.viewDir)));
                float shade = 0.92 + 0.15 * n.y + 0.08 * n.x;
                return float4(_Tint.rgb * shade, _Tint.a + rim * rim * 0.38);
            }
            ENDCG
        }
    }
}
