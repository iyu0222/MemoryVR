Shader "Custom/WallpaperTriplanar"
{
    Properties
    {
        _MainTex ("牆紙圖片 (Wallpaper Texture)", 2D) = "white" {}
        _WallBgColor ("牆壁底色 (Wall Background Color)", Color) = (0.95, 0.95, 0.95, 1)
        _SingleImage ("只顯示單張不重複 (Single Image Mode)", Range(0, 1)) = 1.0
        _Rotation ("圖片旋轉角度 (Rotation 0-360°)", Range(0, 360)) = 0.0
        _ScaleX ("左右寬度縮放 (Scale X)", Float) = 0.2
        _ScaleY ("上下高度縮放 (Scale Y)", Float) = 0.2
        _OffsetX ("左右位置微調 (Offset X)", Float) = 0.0
        _OffsetY ("上下位置微調 (Offset Y)", Float) = 0.0
        _Smoothness ("牆面反光光滑度 (Smoothness)", Range(0, 1)) = 0.15
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows

        sampler2D _MainTex;
        fixed4 _WallBgColor;
        float _SingleImage;
        float _Rotation;
        float _ScaleX;
        float _ScaleY;
        float _OffsetX;
        float _OffsetY;
        half _Smoothness;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
        };

        // 以圖片中心 (0.5, 0.5) 為軸心進行旋轉
        float2 RotateUV(float2 uv, float degrees)
        {
            float rad = radians(degrees);
            float s = sin(rad);
            float c = cos(rad);
            uv -= 0.5;
            float2 rotated = float2(uv.x * c - uv.y * s, uv.x * s + uv.y * c);
            return rotated + 0.5;
        }

        // 取得單一平面的圖片顏色，並套用旋轉與邊界裁切
        fixed4 SampleWallpaper(float2 uv)
        {
            // 先進行中心點旋轉
            uv = RotateUV(uv, _Rotation);

            fixed4 tex = tex2D(_MainTex, uv);
            
            // 判斷旋轉後的座標是否落在 0~1 的單張圖片範圍內
            float inBounds = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
            float mask = lerp(1.0, inBounds, _SingleImage);
            
            float finalAlpha = mask * tex.a;
            return fixed4(lerp(_WallBgColor.rgb, tex.rgb, finalAlpha), 1.0);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 blend = pow(abs(IN.worldNormal), 8.0);
            blend /= (blend.x + blend.y + blend.z);

            float2 uvX = float2(IN.worldPos.z * _ScaleX + _OffsetX, IN.worldPos.y * _ScaleY + _OffsetY);
            float2 uvY = float2(IN.worldPos.x * _ScaleX + _OffsetX, IN.worldPos.z * _ScaleY + _OffsetY);
            float2 uvZ = float2(IN.worldPos.x * _ScaleX + _OffsetX, IN.worldPos.y * _ScaleY + _OffsetY);

            fixed4 cx = SampleWallpaper(uvX);
            fixed4 cy = SampleWallpaper(uvY);
            fixed4 cz = SampleWallpaper(uvZ);

            fixed4 col = cx * blend.x + cy * blend.y + cz * blend.z;
            
            o.Albedo = col.rgb;
            o.Metallic = 0.0;
            o.Smoothness = _Smoothness;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
