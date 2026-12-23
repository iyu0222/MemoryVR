Shader "Custom/WhiteTileTriplanar"
{
    Properties
    {
        _TileColor ("磁磚顏色 (Tile Color)", Color) = (0.96, 0.96, 0.96, 1)
        _LineColor ("縫隙顏色 (Line Color)", Color) = (0.08, 0.08, 0.08, 1)
        _Scale ("磁磚密度/大小 (Scale)", Float) = 2.0
        _LineWidth ("黑線粗細 (Line Width)", Range(0.01, 0.3)) = 0.05
        _Smoothness ("磁磚反光光滑度 (Smoothness)", Range(0, 1)) = 0.65
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        fixed4 _TileColor;
        fixed4 _LineColor;
        float _Scale;
        float _LineWidth;
        half _Smoothness;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
        };

        // 計算單一平面的格子與黑線（反鋸齒：依畫面上一個像素的大小柔化邊緣，
        // 遠處線條太細時漸漸變成平均顏色，避免在 VR 裡斷裂閃爍）
        float GetGridMask(float2 uv)
        {
            float2 g = uv * _Scale;
            float2 grid = frac(g);
            float2 w = max(fwidth(g), 1e-4);
            float2 border = smoothstep(_LineWidth - w, _LineWidth + w, grid)
                          * smoothstep(1.0 - _LineWidth + w, 1.0 - _LineWidth - w, grid);
            float2 fade = saturate((w - _LineWidth * 0.5) / (_LineWidth * 1.5));
            border = lerp(border, 1.0 - 2.0 * _LineWidth, fade);
            return border.x * border.y; // 1 為白磁磚，0 為黑縫線
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            // 依據模型法線方向計算三向投射權重
            float3 blend = abs(IN.worldNormal);
            blend /= (blend.x + blend.y + blend.z);

            float maskX = GetGridMask(IN.worldPos.zy);
            float maskY = GetGridMask(IN.worldPos.xz);
            float maskZ = GetGridMask(IN.worldPos.xy);

            float tileMask = maskX * blend.x + maskY * blend.y + maskZ * blend.z;

            // 混合黑縫與白磁磚顏色
            o.Albedo = lerp(_LineColor.rgb, _TileColor.rgb, tileMask);
            // 讓白磁磚有微微亮面反光，黑縫則無反光
            o.Smoothness = _Smoothness * tileMask;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
