Shader "Custom/CubemapMask"
{
    Properties
    {
        _Tint ("色調 (Tint Color)", Color) = (1, 1, 1, 1)
        _Exposure ("曝光亮度 (Exposure)", Range(0, 8)) = 1.0
        _Rotation ("旋轉 (Rotation)", Range(0, 360)) = 0
        [NoScaleOffset] _Tex ("立方體貼圖 (Cubemap)", CUBE) = "grey" {}
    }

    SubShader
    {
        // 維持在 Geometry-1，先於一般物件渲染並寫入深度以達到遮罩效果
        Tags { "RenderType"="Opaque" "Queue"="Geometry-1" }

        Pass
        {
            ZWrite On
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 viewDir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            samplerCUBE _Tex;
            half4 _Tex_HDR;
            fixed4 _Tint;
            half _Exposure;
            float _Rotation;

            // 與內建 Skybox/Cubemap 相同的旋轉方式，兩者才能無縫接在一起
            float3 RotateY(float3 v, float degrees)
            {
                float a = degrees * UNITY_PI / 180.0;
                float s, c;
                sincos(a, s, c);
                float2x2 m = float2x2(c, -s, s, c);
                return float3(mul(m, v.xz), v.y).xzy;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                
                // 計算世界空間下「攝影機指向頂點」的方向，用來取樣 Cubemap
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.viewDir = worldPos - _WorldSpaceCameraPos;
                
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 根據視角方向讀取 Cubemap（不需要模型有 UV 座標）
                half4 tex = texCUBE(_Tex, RotateY(i.viewDir, -_Rotation));
                
                // 解碼 HDR 亮度並套用色調與曝光度（與 Unity 內建 Skybox 質感一致）
                half3 c = DecodeHDR(tex, _Tex_HDR);
                c = c * _Tint.rgb * unity_ColorSpaceDouble.rgb * _Exposure;
                
                return fixed4(c, 1.0);
            }
            ENDCG
        }
    }
}
