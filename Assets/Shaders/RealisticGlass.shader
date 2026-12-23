Shader "Custom/RealisticGlass"
{
    Properties
    {
        _GlassColor ("玻璃底色 (Glass Tint)", Color) = (0.85, 0.95, 0.98, 1)
        _EdgeColor ("邊緣反光色 (Edge Reflection)", Color) = (1, 1, 1, 1)
        _Opacity ("基礎不透明度 (Center Opacity)", Range(0, 0.8)) = 0.12
        _EdgeOpacity ("斜角邊緣不透明度 (Edge Opacity)", Range(0, 1)) = 0.65
        _FresnelPower ("邊緣反光銳利度 (Fresnel Power)", Range(0.5, 8.0)) = 3.5
        _Smoothness ("玻璃鏡面反光度 (Smoothness)", Range(0.5, 1)) = 0.96
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 200
        
        // 關鍵修改：關閉背面剔除，正反兩面都能正常顯示透明
        Cull Off

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows alpha:fade

        fixed4 _GlassColor;
        fixed4 _EdgeColor;
        half _Opacity;
        half _EdgeOpacity;
        float _FresnelPower;
        half _Smoothness;

        struct Input
        {
            float3 viewDir;
            float3 worldNormal;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            // 使用 abs() 確保即使模型法線翻面，正反兩面都能正確計算透明角度
            float ndotv = abs(dot(normalize(IN.viewDir), normalize(IN.worldNormal)));
            float fresnel = pow(1.0 - saturate(ndotv), _FresnelPower);

            o.Albedo = lerp(_GlassColor.rgb, _EdgeColor.rgb, fresnel);
            o.Metallic = 0.05;
            o.Smoothness = _Smoothness;
            o.Alpha = lerp(_Opacity, _EdgeOpacity, fresnel);
        }
        ENDCG
    }
    FallBack "Transparent/VertexLit"
}
