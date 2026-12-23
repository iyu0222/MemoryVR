// 泳池的水：低頭看是清澈的水，越斜著看倒影越明顯（和真的水一樣）。
// 倒影用「從這隻眼睛看過去，光被有波紋的水面反射到哪裡」去找顏色，左右眼各算各的，所以有深度。
Shader "Custom/CleanPlanarWater"
{
    Properties
    {
        _WaterColor ("水的顏色 (Alpha = 混濁程度，越低越看得到池底)", Color) = (0.1, 0.55, 0.75, 0.45)

        [Header(Reflection)]
        _ReflectionNear ("低頭正看時的倒影強度", Range(0, 1)) = 0.32
        _ReflectionFar ("斜斜看過去時的倒影強度", Range(0, 1)) = 0.85
        _FresnelPower ("變強的快慢", Range(1, 6)) = 2.6
        _ReflectionTint ("倒影色調", Color) = (0.93, 0.98, 1, 1)
        _ReflectionDepth ("倒影裡的東西大約多遠（公尺）", Range(0.5, 15)) = 4

        [Header(Waves)]
        _WaveSpeed ("水波流動速度", Float) = 0.8
        _WaveScale ("水波密度", Float) = 1.6
        _WaveSlope ("水波起伏（越大倒影越晃）", Range(0, 0.08)) = 0.016
        _WaveFade ("水波在多遠之後變平（公尺）", Float) = 14

        [Header(Footstep ripple)]
        _RippleStrength ("人物漣漪強度", Range(0, 2)) = 0.8
        _RippleRadius ("人物漣漪範圍", Float) = 2.5

        [HideInInspector] _ReflectionTex ("Reflection Texture", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 100

        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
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
                float3 worldPos : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _WaterColor, _ReflectionTint;
            float _ReflectionNear, _ReflectionFar, _FresnelPower, _ReflectionDepth;
            float _WaveSpeed, _WaveScale, _WaveSlope, _WaveFade;
            float _RippleStrength, _RippleRadius;
            float4 _PlayerPos;
            sampler2D _ReflectionTex;
            float4x4 _WaterReflectionVP;

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            // 一道波的斜率
            float2 wave (float2 p, float2 dir, float freq, float speed, float t)
            {
                return dir * cos(dot(p, dir) * freq + t * speed);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 toEye = _WorldSpaceCameraPos - i.worldPos;
                float eyeDist = length(toEye);
                float3 view = toEye / max(eyeDist, 0.001);

                // 1. 水波：幾道方向和大小都不同的波疊在一起，看不出重複的花紋
                float2 p = i.worldPos.xz * _WaveScale;
                float t = _Time.y * _WaveSpeed;
                p += 0.35 * float2(sin(p.y * 0.61 + t * 0.4), cos(p.x * 0.53 - t * 0.33));
                float2 slope = wave(p, float2(0.86, 0.51), 1.0, 0.9, t)
                             + wave(p, float2(-0.42, 0.91), 1.7, 1.2, t) * 0.7
                             + wave(p, float2(0.21, -0.98), 2.9, 1.7, t) * 0.45
                             + wave(p, float2(-0.95, -0.31), 4.7, 2.3, t) * 0.25;
                slope *= _WaveSlope / (1.0 + eyeDist * eyeDist / (_WaveFade * _WaveFade));

                // 人物走動時的漣漪
                float2 fromPlayer = i.worldPos.xz - _PlayerPos.xz;
                float dist = length(fromPlayer);
                float mask = saturate(1.0 - dist / _RippleRadius);
                float ring = cos(dist * 12.0 - _Time.y * 8.0) * mask * mask * _RippleStrength;
                slope += fromPlayer / max(dist, 0.05) * ring * 0.03;

                float3 n = normalize(float3(-slope.x, 1.0, -slope.y));

                // 2. 倒影：沿反射方向往外走一段，看那個位置在倒影畫面的哪裡
                float3 r = reflect(-view, n);
                r.y = max(r.y, 0.02);
                float4 clip = mul(_WaterReflectionVP, float4(i.worldPos + normalize(r) * _ReflectionDepth, 1.0));
                float2 uv = clamp(clip.xy / max(clip.w, 0.0001) * 0.5 + 0.5, 0.002, 0.998);
                fixed3 refl = tex2D(_ReflectionTex, uv).rgb * _ReflectionTint.rgb;

                // 3. 越斜看倒影越強
                float facing = saturate(dot(view, n));
                float f = lerp(_ReflectionNear, _ReflectionFar, pow(1.0 - facing, _FresnelPower));

                // 4. 池底透過水看到的部分由混合模式處理：水色蓋在池底上，倒影再蓋在水上
                float body = _WaterColor.a * (1.0 - f);
                fixed3 rgb = _WaterColor.rgb * body + refl * f;
                rgb += saturate(ring) * 0.02;
                return fixed4(rgb, saturate(body + f));
            }
            ENDCG
        }
    }
}
