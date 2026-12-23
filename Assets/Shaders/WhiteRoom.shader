// 純白房間：不受燈光影響。每一面的白有一點點不同、牆角稍微暗一點，才看得出是一個房間。
Shader "Custom/WhiteRoom"
{
    Properties
    {
        _Color ("白色", Color) = (1, 1, 1, 1)
        _Shade ("牆角的陰影深淺", Range(0, 0.4)) = 0.13
        _ShadeWidth ("牆角陰影的寬度（公尺）", Float) = 1.1
        _Center ("房間中心", Vector) = (0, 0, 0, 0)
        _Half ("房間一半的大小", Vector) = (5, 2, 7, 0)
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Shade, _ShadeWidth;
            float4 _Center, _Half;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; half3 n : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.n = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 離另外兩組牆面多近（自己這一面不算）
                float3 gap = _Half.xyz - abs(i.world - _Center.xyz) + abs(i.n) * 100.0;
                float3 s = exp(-max(gap, 0.0) / _ShadeWidth * 2.2);
                float corner = 1.0 - (1.0 - s.x) * (1.0 - s.y) * (1.0 - s.z);
                float face = 0.985 + 0.015 * i.n.y * -1.0 - 0.02 * abs(i.n.x); // 天花板最亮、地板和側牆略暗
                // 一點點雜訊，避免漸層出現一圈一圈的色階
                float dither = (frac(sin(dot(i.pos.xy, float2(12.9898, 78.233))) * 43758.5453) - 0.5) / 255.0;
                return fixed4(_Color.rgb * (face - corner * _Shade) + dither, 1.0);
            }
            ENDCG
        }
    }
}
