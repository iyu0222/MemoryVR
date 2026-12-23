// 被抓到時貼在眼前的臉：中央顯示臉，周圍是黑暗，永遠畫在場景前面
Shader "Custom/JumpscareFace"
{
    Properties
    {
        _MainTex ("Face", 2D) = "black" {}
        _Crop ("Crop (offset xy, size zw)", Vector) = (0.09, 0.34, 0.62, 0.46)
        _Spread ("Quad size / face size", Float) = 3
        _Dark ("Darkness around the face", Range(0,1)) = 0.96
        _Alpha ("Alpha", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Always ZWrite Off Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Crop;
            float _Spread, _Dark, _Alpha;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * _Spread;          // 臉的範圍是 -0.5 ~ 0.5
                float r = length(p);
                // 只留下眼睛和嘴巴附近，其餘沉進黑暗裡
                float face = 1 - smoothstep(0.1, 0.47, length(p * float2(1, 0.86)));
                fixed3 tex = tex2D(_MainTex, _Crop.xy + saturate(p + 0.5) * _Crop.zw).rgb;
                fixed3 c = pow(tex, 1.9) * fixed3(1, 0.74, 0.5) * face;
                // 黑暗往外淡掉，邊緣不會看到方框
                float dark = _Dark * (1 - smoothstep(0.75, 0.5 * _Spread, r));
                return fixed4(c, dark * _Alpha);
            }
            ENDCG
        }
    }
}
