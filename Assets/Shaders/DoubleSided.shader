Shader "Custom/DoubleSided"
{
    Properties
    {
        _Color ("Color", Color) = (0.6, 0.4, 0.8, 1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.25
        _Metallic ("Metallic", Range(0,1)) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        Cull Off

        CGPROGRAM
        // 關鍵修正 1：加上 addshadow 讓雙面模型能正確投射與接收陽光陰影
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex;
        
        struct Input 
        { 
            float2 uv_MainTex;
            // 關鍵修正 2：偵測目前渲染的是正面還是背面
            fixed facing : VFACE; 
        };

        half _Glossiness;
        half _Metallic;
        fixed4 _Color;

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D (_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = c.a;
            
            // 關鍵修正 3：如果是背面，將法線翻轉朝外，讓陽光能正確照亮並產生陰影
            o.Normal = float3(0, 0, IN.facing < 0 ? -1 : 1);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
