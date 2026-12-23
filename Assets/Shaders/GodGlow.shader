// 奶神降臨用的發光效果：光暈（放射狀光芒）、光柱、金色光點，都是疊加發光
Shader "Custom/GodGlow"
{
    Properties
    {
        _Color ("顏色", Color) = (1, 0.85, 0.5, 1)
        _Intensity ("亮度", Range(0, 4)) = 1
        [KeywordEnum(Halo, Beam, Spark)] _Mode ("用途", Float) = 0
        _Rays ("光芒數量", Float) = 14
        _Spin ("光芒轉速", Float) = 0.15
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _MODE_HALO _MODE_BEAM _MODE_SPARK
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float3 normal : NORMAL; fixed4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float edge : TEXCOORD1; fixed4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };

            fixed4 _Color; half _Intensity; float _Rays; float _Spin;

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                // 光柱：側面看起來中間亮、邊緣淡
                float3 n = normalize(UnityObjectToWorldNormal(v.normal));
                float3 vd = normalize(WorldSpaceViewDir(v.vertex));
                o.edge = abs(dot(n, vd));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float a;
            #if defined(_MODE_BEAM)
                // 圓柱 UV 的 y 從下到上：底部亮，往上漸淡
                a = pow(i.edge, 2.5) * smoothstep(0.0, 0.08, i.uv.y) * (1.0 - i.uv.y) * (0.85 + 0.15 * sin(_Time.y * 2.0 + i.uv.y * 12.0));
            #elif defined(_MODE_SPARK)
                float d = length(i.uv - 0.5) * 2.0;
                a = saturate(1.0 - d); a *= a;
            #else
                float2 p = i.uv - 0.5;
                float r = length(p) * 2.0;
                float ang = atan2(p.y, p.x);
                float rays = pow(abs(sin(ang * _Rays * 0.5 + _Time.y * _Spin * 6.2831)), 8.0) * saturate(1.0 - r) * 0.8;
                float core = pow(saturate(1.0 - r), 2.2);
                a = saturate(core + rays);
            #endif
                fixed4 c = _Color * i.color;
                return fixed4(c.rgb * _Intensity, saturate(a * c.a));
            }
            ENDCG
        }
    }
}
