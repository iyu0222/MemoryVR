Shader "Custom/InteractiveGrassFlower"
{
    Properties
    {
        _BaseColor ("花草主色 (Base Color)", Color) = (0.25, 0.72, 0.28, 1)
        _TipColor ("花草頂端漸層色 (Tip Color)", Color) = (0.55, 0.92, 0.35, 1)
        _WindSpeed ("微風吹拂速度 (Wind Speed)", Float) = 1.5
        _WindStrength ("微風搖曳幅度 (Wind Strength)", Range(0, 0.5)) = 0.08
        _PushRadius ("人物踩踏感應半徑 (Push Radius)", Float) = 1.2
        _PushStrength ("被壓倒的強度 (Push Strength)", Range(0, 2)) = 0.85
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        Cull Off

        CGPROGRAM
        // 關鍵修正 1：加上 target 3.0 確保 vertex:vert + addshadow 陰影通道完整編譯
        #pragma surface surf Standard fullforwardshadows vertex:vert addshadow
        #pragma target 3.0

        fixed4 _BaseColor;
        fixed4 _TipColor;
        float _WindSpeed;
        float _WindStrength;
        float _PushRadius;
        float _PushStrength;

        float4 _GlobalPlayerPos;

        struct Input
        {
            float3 worldPos;
            float localHeight;
            // 關鍵修正 2：偵測花瓣/草葉正反面，確保兩面都能正確接收陽光與陰影
            fixed facing : VFACE;
        };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);

            float4 worldPos = mul(unity_ObjectToWorld, v.vertex);
            float heightFactor = saturate(v.vertex.y);
            o.localHeight = heightFactor;

            // 1. 自然微風擺動
            float wind = sin(_Time.y * _WindSpeed + worldPos.x * 1.5 + worldPos.z * 1.2) * _WindStrength * heightFactor;
            worldPos.x += wind;

            // 2. 人物踩踏推開與下壓效果
            float3 dir = worldPos.xyz - _GlobalPlayerPos.xyz;
            dir.y = 0;
            float dist = length(dir);

            float pushMask = saturate(1.0 - (dist / _PushRadius)) * heightFactor;
            
            if (dist > 0.001 && pushMask > 0.001)
            {
                float3 pushDir = normalize(dir);
                worldPos.xz += pushDir.xz * pushMask * _PushStrength;
                worldPos.y -= pushMask * _PushStrength * 0.65;
            }

            v.vertex = mul(unity_WorldToObject, worldPos);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            o.Albedo = lerp(_BaseColor.rgb, _TipColor.rgb, IN.localHeight);
            o.Metallic = 0.0;
            o.Smoothness = 0.25;
            
            // 關鍵修正 3：背面法線自動翻轉，防止背面整片黑掉或收不到陰影
            o.Normal = float3(0, 0, IN.facing < 0 ? -1 : 1);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
