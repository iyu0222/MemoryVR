Shader "Custom/FogBarrier"
{
    Properties
    {
        _MainColor ("迷霧顏色", Color) = (0.4, 0.7, 1.0, 0.6)
        _EdgeColor ("邊緣發光顏色", Color) = (0.8, 0.95, 1.0, 0.9)
        _Speed ("流動速度 (X, Y)", Vector) = (0.2, 0.3, 0, 0)
        _Scale ("迷霧紋理縮放", Float) = 3.0
        _FresnelPower ("邊緣漸層強度", Range(0.5, 5.0)) = 2.0
        _Glow ("自體發光（0 = 完全靠場景燈光）", Range(0, 1)) = 0.12
        _Fade ("淡出（1 = 完整，0 = 消失）", Range(0, 1)) = 1
        _EdgeSoft ("門框邊緣柔化距離（公尺）", Range(0.01, 1)) = 0.35
        _FresnelAmount ("邊緣顏色混入量（0 = 不要外框）", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 200
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        CGPROGRAM
        // 受場景燈光影響，暗的房間裡霧也是暗的，不會像燈一樣發亮
        // 只畫正反兩個大面，薄薄的側面不畫（不然會變成一圈發光的外框）
        // 四周往門框方向淡出，就算方塊比門洞大一點，也不會在牆面上露出邊框
        #pragma surface surf Lambert alpha:fade vertex:vert noshadow
        #pragma target 3.0

        fixed4 _MainColor;
        fixed4 _EdgeColor;
        float4 _Speed;
        float _Scale;
        float _FresnelPower;
        float _Glow;
        float _Fade;
        float _EdgeSoft;
        float _FresnelAmount;

        struct Input
        {
            float3 worldPos;
            float3 viewDir;
            float4 objData; // xy = 物件空間位置, z = 物件空間法線 z
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.objData = float4(v.vertex.xy, v.normal.z, 0);
        }

        // 簡易程式化雜訊產生器 (不需外部貼圖)
        float hash(float2 p)
        {
            return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
        }

        float noise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = hash(i);
            float b = hash(i + float2(1.0, 0.0));
            float c = hash(i + float2(0.0, 1.0));
            float d = hash(i + float2(1.0, 1.0));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        float fbm(float2 p)
        {
            float v = 0.0;
            float a = 0.5;
            for (int i = 0; i < 4; i++)
            {
                v += a * noise(p);
                p *= 2.0;
                a *= 0.5;
            }
            return v;
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            // 利用世界座標產生三平面混合的流動迷霧，避免模型沒有 UV 的問題
            float2 uv1 = (IN.worldPos.xy + _Time.y * _Speed.xy) * _Scale;
            float2 uv2 = (IN.worldPos.zy - _Time.y * _Speed.xy * 0.8) * _Scale;
            
            float fog1 = fbm(uv1);
            float fog2 = fbm(uv2 + fog1 * 0.5);
            float combinedFog = (fog1 + fog2) * 0.5;

            // 邊緣視角漸層
            float fresnel = pow(1.0 - saturate(abs(dot(normalize(IN.viewDir), o.Normal))), _FresnelPower);
            
            fixed4 finalCol = lerp(_MainColor, _EdgeColor, fresnel * combinedFog * _FresnelAmount);

            // 側面（法線不是朝前後）完全透明
            float face = step(0.5, abs(IN.objData.z));
            // 依實際尺寸（公尺）計算離邊緣多遠，越靠近門框越淡
            float sx = length(float3(unity_ObjectToWorld[0].x, unity_ObjectToWorld[1].x, unity_ObjectToWorld[2].x));
            float sy = length(float3(unity_ObjectToWorld[0].y, unity_ObjectToWorld[1].y, unity_ObjectToWorld[2].y));
            float dx = (0.5 - abs(IN.objData.x)) * sx;
            float dy = (0.5 - abs(IN.objData.y)) * sy;
            float edge = smoothstep(0.0, _EdgeSoft, min(dx, dy));

            o.Albedo = finalCol.rgb;
            o.Emission = finalCol.rgb * _Glow;
            o.Alpha = saturate(finalCol.a * (0.4 + combinedFog * 0.8)) * _Fade * face * edge;
        }
        ENDCG
    }
}
