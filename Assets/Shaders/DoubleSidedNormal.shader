Shader "Custom/DoubleSidedNormal"
{
    Properties
    {
        _Color ("顏色疊加 (Color)", Color) = (1, 1, 1, 1)
        _MainTex ("顏色貼圖 (Albedo RGB)", 2D) = "white" {}
        [Normal] _BumpMap ("法線貼圖 (Normal Map)", 2D) = "bump" {}
        _BumpScale ("凹凸強度 (Normal Strength)", Range(0, 3)) = 1.0
        _Glossiness ("光滑度 (Smoothness)", Range(0,1)) = 0.25
        _Metallic ("金屬度 (Metallic)", Range(0,1)) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        Cull Off

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        half _BumpScale;
        half _Glossiness;
        half _Metallic;
        fixed4 _Color;

        struct Input 
        { 
            float2 uv_MainTex;
            float2 uv_BumpMap;
            fixed facing : VFACE; 
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D (_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = c.a;

            // 讀取法線貼圖並套用凹凸強度
            fixed3 normalTex = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);
            
            // 若渲染的是模型背面，自動翻轉法線 Z 軸，確保背面凹凸光影方向正確
            if (IN.facing < 0)
            {
                normalTex.z *= -1;
            }
            o.Normal = normalTex;
        }
        ENDCG

        // 獨立強制雙面陰影投射通道：保證正反兩面都能擋住陽光產生影子
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            struct v2f {
                V2F_SHADOW_CASTER;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
