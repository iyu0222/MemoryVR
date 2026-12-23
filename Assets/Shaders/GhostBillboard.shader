// 追人的鬼（平面圖片）：把四周的白色背景去掉、邊緣淡進黑暗，不會看到一個方框在飄。
// 受場景燈光影響（紅色房間裡會被染紅），另外帶一點自體發光，暗處也看得到輪廓。
Shader "Custom/GhostBillboard"
{
    Properties
    {
        _MainTex ("圖片", 2D) = "white" {}
        _Color ("顏色", Color) = (1, 1, 1, 1)
        _Center ("中心（uv）", Vector) = (0.5, 0.47, 0, 0)
        _Radius ("橢圓半徑（uv）", Vector) = (0.5, 0.56, 0, 0)
        _Inner ("完全保留的範圍（0~1）", Range(0, 1)) = 0.62
        _Edge ("開始淡出的位置（0~1）", Range(0, 1)) = 0.86
        _Emit ("自體發光", Range(0, 1)) = 0.3
        _Wobble ("邊緣蠕動", Range(0, 0.05)) = 0.015
        _Face ("保護：嘴巴（中心 xy、半徑 zw）", Vector) = (0.40, 0.52, 0.19, 0.11)
        _Belly ("保護：尿布與雙手（中心 xy、半徑 zw）", Vector) = (0.55, 0.25, 0.38, 0.17)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 200
        Cull Off
        ZWrite Off

        CGPROGRAM
        #pragma surface surf Lambert alpha:fade noshadow
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        float4 _Center, _Radius;
        float _Inner, _Edge, _Emit, _Wobble;
        float4 _Face, _Belly;

        struct Input { float2 uv_MainTex; };

        // 臉和尿布（含雙手）本身就是白色或灰色，要保護起來不被去背
        float Ellipse(float2 uv, float4 e) { float2 d = (uv - e.xy) / e.zw; return 1 - smoothstep(0.75, 1.0, length(d)); }

        void surf (Input IN, inout SurfaceOutput o)
        {
            float2 uv = IN.uv_MainTex;
            float2 p = (uv - _Center.xy) / _Radius.xy;
            float ang = atan2(p.y, p.x);
            // 邊緣慢慢蠕動，像煙一樣
            float wob = 1 + _Wobble * 6 * sin(ang * 5 + _Time.y * 2.3) * sin(ang * 3 - _Time.y * 1.7);
            float e = length(p) * wob;

            fixed3 c = tex2D(_MainTex, uv).rgb;
            float maxc = max(c.r, max(c.g, c.b));
            float sat = maxc - min(c.r, min(c.g, c.b));
            // 沒有顏色（灰白）的部分 = 背景
            float bg = smoothstep(0.22, 0.08, sat) * smoothstep(0.04, 0.22, maxc);
            float protect = max(Ellipse(uv, _Face), Ellipse(uv, _Belly));
            float key = bg * (1 - protect);

            float alpha = (1 - key) * (1 - smoothstep(_Edge, 1.0, e));
            c *= lerp(1, 0.55, smoothstep(_Inner, 1.0, e));

            o.Albedo = c * _Color.rgb;
            o.Emission = c * _Color.rgb * _Emit;
            o.Alpha = alpha * _Color.a;
        }
        ENDCG
    }
}
