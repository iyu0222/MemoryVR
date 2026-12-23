// 鏡面：左右眼各讀自己的那張圖。邊緣有一點老鏡子的暗沉，走遠時淡成模糊的銀灰色。
Shader "Custom/PlanarMirror"
{
    Properties
    {
        [HideInInspector] _LeftTex ("左眼", 2D) = "gray" {}
        [HideInInspector] _RightTex ("右眼", 2D) = "gray" {}
        _Tint ("鏡面色調", Color) = (0.93, 0.97, 0.98, 1)
        _Brightness ("映出畫面的亮度", Range(0.5, 2)) = 1.2
        _FarColor ("走遠時的顏色", Color) = (0.42, 0.47, 0.5, 1)
        _EdgeDark ("邊緣暗沉", Range(0, 1)) = 0.35
        _Live ("映出畫面", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _LeftTex, _RightTex;
            fixed4 _Tint, _FarColor;
            half _EdgeDark, _Live, _Brightness;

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
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = float2(1.0 - i.uv.x, i.uv.y); // 鏡像
                fixed3 c = unity_StereoEyeIndex == 0 ? tex2D(_LeftTex, uv).rgb : tex2D(_RightTex, uv).rgb;
                float2 e = min(i.uv, 1.0 - i.uv);
                half edge = smoothstep(0.0, 0.09, min(e.x, e.y * 1.6));
                fixed3 far = _FarColor.rgb * (0.75 + 0.35 * i.uv.y + 0.12 * sin((i.uv.x + i.uv.y) * 6.0));
                c = lerp(far, c * _Tint.rgb * _Brightness, _Live);
                return fixed4(c * lerp(1.0 - _EdgeDark, 1.0, edge), 1.0);
            }
            ENDCG
        }
    }
}
