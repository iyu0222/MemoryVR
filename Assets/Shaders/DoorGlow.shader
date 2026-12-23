// 霧牆的發光外框：每條邊是一條永遠面向玩家的光帶。
// 看得到的地方最亮；被牆擋住的地方也畫，稍微淡一點，所以隔著牆也找得到門。
Shader "Custom/DoorGlow"
{
    Properties
    {
        _Color ("光的顏色", Color) = (0.1, 0.72, 1, 1)
        _Core ("中心的顏色", Color) = (0.9, 1, 1, 1)
        _Width ("光帶半寬（公尺）", Float) = 0.22
        _MinAngle ("再遠也至少這麼寬（距離的比例）", Range(0, 0.05)) = 0.011
        _Behind ("隔著牆時的亮度", Range(0, 1)) = 0.6
        _Intensity ("亮度", Range(0, 1.5)) = 1
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    fixed4 _Color, _Core;
    float _Width, _MinAngle, _Behind, _Intensity;

    struct appdata
    {
        float4 vertex : POSITION;   // 這條邊的端點
        float3 normal : NORMAL;     // 這條邊的方向
        float2 uv : TEXCOORD0;      // x = 往旁邊展開（-1~1），y = 往端點外延伸（-1、0、1）
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };
    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

    v2f vert (appdata v)
    {
        v2f o;
        UNITY_SETUP_INSTANCE_ID(v);
        UNITY_INITIALIZE_OUTPUT(v2f, o);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
        float3 dir = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
        float3 view = world - _WorldSpaceCameraPos;
        float width = max(_Width, length(view) * _MinAngle);
        float3 side = normalize(cross(dir, view) + float3(0, 1e-5, 0));
        world += side * v.uv.x * width + dir * v.uv.y * width;
        o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
        o.uv = v.uv;
        return o;
    }

    fixed4 shade (float2 uv, float amount)
    {
        float d = saturate(length(uv));
        float halo = pow(1.0 - d, 2.4);
        float core = smoothstep(0.26, 0.08, d);
        fixed3 c = lerp(_Color.rgb, _Core.rgb, core * 0.8);
        return fixed4(c, saturate(halo * 0.75 + core * 0.9) * saturate(_Intensity * amount));
    }
    ENDCG

    SubShader
    {
        Tags { "Queue"="Transparent+50" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        // 被擋住的部分
        Pass
        {
            ZTest Greater
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            fixed4 frag (v2f i) : SV_Target { return shade(i.uv, _Behind); }
            ENDCG
        }
        // 直接看得到的部分
        Pass
        {
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            fixed4 frag (v2f i) : SV_Target { return shade(i.uv, 1.0); }
            ENDCG
        }
    }
}
