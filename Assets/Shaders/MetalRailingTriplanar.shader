Shader "Custom/SimpleMetal_NoSkybox"
{
    Properties
    {
        _BaseColor ("金屬主色 (Metal Color)", Color) = (0.78, 0.80, 0.84, 1)
        _SpecColor ("高光顏色 (Specular Color)", Color) = (1, 1, 1, 1)
        _Metallic ("金屬度 (Metallic)", Range(0, 1)) = 0.85
        _Smoothness ("高光銳利度 (Smoothness)", Range(0, 1)) = 0.82
        _SpecIntensity ("高光強度倍率 (Specular Intensity)", Range(1, 5)) = 2.0
        _RimPower ("邊緣金屬光澤範圍 (Rim Power)", Range(0.5, 8)) = 3.0
        _RimIntensity ("邊緣光澤強度 (Rim Intensity)", Range(0, 2)) = 0.6
        _BrushScale ("拉絲紋理密度 (Brush Scale)", Float) = 60.0
        _BrushStrength ("拉絲深淺程度 (Brush Strength)", Range(0, 0.3)) = 0.08
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        // 自訂光照模型 StandardNoSky，移除天空盒反射並強化直接光高光
        #pragma surface surf StandardNoSky fullforwardshadows
        #pragma target 3.0
        #include "UnityPBSLighting.cginc"

        fixed4 _BaseColor;
        half _Metallic;
        half _Smoothness;
        half _SpecIntensity;
        half _RimPower;
        half _RimIntensity;
        float _BrushScale;
        half _BrushStrength;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            float3 viewDir;
        };

        float Hash(float2 p)
        {
            return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
        }

        float GetBrushedMetal(float2 uv)
        {
            float2 stretchedUV = float2(uv.x * _BrushScale, uv.y * (_BrushScale * 0.08));
            float2 i = floor(stretchedUV);
            float2 f = frac(stretchedUV);
            f = f * f * (3.0 - 2.0 * f);

            float a = Hash(i);
            float b = Hash(i + float2(1.0, 0.0));
            float c = Hash(i + float2(0.0, 1.0));
            float d = Hash(i + float2(1.0, 1.0));

            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        // 自訂 PBR 光照：清除天空盒反射，放大燈光高光
        inline half4 LightingStandardNoSky(SurfaceOutputStandard s, float3 viewDir, UnityGI gi)
        {
            // 1. 徹底關閉環境天空盒鏡面反射
            gi.indirect.specular = half3(0, 0, 0);

            // 2. 強化直接光源（如 Directional Light / Point Light）的高光亮度
            gi.light.color *= _SpecIntensity;

            // 計算標準 PBR 光照
            half4 pbr = LightingStandard(s, viewDir, gi);

            // 3. 加入金屬邊緣輪廓光澤（Fresnel Rim），彌補無環境反射時的立體感
            half rim = 1.0 - saturate(dot(normalize(viewDir), s.Normal));
            half3 rimLight = pow(rim, _RimPower) * _BaseColor.rgb * _RimIntensity;

            pbr.rgb += rimLight;
            return pbr;
        }

        inline void LightingStandardNoSky_GI(SurfaceOutputStandard s, UnityGIInput data, inout UnityGI gi)
        {
            LightingStandard_GI(s, data, gi);
            gi.indirect.specular = half3(0, 0, 0); // 確保 GI 初始化也不採樣天空盒
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 blend = abs(IN.worldNormal);
            blend /= (blend.x + blend.y + blend.z);

            float brushX = GetBrushedMetal(IN.worldPos.zy);
            float brushY = GetBrushedMetal(IN.worldPos.xz);
            float brushZ = GetBrushedMetal(IN.worldPos.xy);

            float brush = brushX * blend.x + brushY * blend.y + brushZ * blend.z;
            float variation = (brush - 0.5) * _BrushStrength;

            o.Albedo = saturate(_BaseColor.rgb + variation);
            o.Metallic = _Metallic;
            o.Smoothness = saturate(_Smoothness + variation * 1.5);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
