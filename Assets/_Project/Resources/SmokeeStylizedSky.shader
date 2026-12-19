// 【A 新增】卡通風天空：三段漸層＋太陽光暈＋慢慢飄的雲。
// 顏色由 StylizedSky.cs 每幀依場景的霧、環境光、太陽給，所以和燈光永遠一致；
// 地平線顏色 = 霧的顏色，遠處的建築與邊界會融進天空裡。
Shader "Smokee/StylizedSky"
{
    Properties
    {
        _ZenithColor ("天頂顏色", Color) = (0.35, 0.29, 0.53, 1)
        _MidColor ("中段顏色", Color) = (0.75, 0.5, 0.5, 1)
        _HorizonColor ("地平線顏色（同霧）", Color) = (0.8, 0.58, 0.45, 1)
        _SunColor ("太陽顏色", Color) = (1, 0.55, 0.3, 1)
        _CloudLight ("雲的亮面", Color) = (1, 0.85, 0.75, 1)
        _CloudDark ("雲的暗面", Color) = (0.65, 0.48, 0.55, 1)
        _SunDirection ("太陽方向", Vector) = (0, 0.3, 1, 0)
        _HorizonHeight ("地平線霧帶高度", Range(0, 0.5)) = 0.08
        _SunSize ("太陽大小", Range(0, 0.2)) = 0.045
        _CloudAmount ("雲量", Range(0, 1)) = 0.48
        _CloudScale ("雲的細碎程度", Float) = 1.1
        _CloudSpeed ("雲飄動速度", Float) = 0.012
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            fixed4 _ZenithColor, _MidColor, _HorizonColor, _SunColor, _CloudLight, _CloudDark;
            float4 _SunDirection;
            float _HorizonHeight, _SunSize, _CloudAmount, _CloudScale, _CloudSpeed;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float hash21 (float2 p)
            {
                p = frac(p * float2(123.34, 345.45));
                p += dot(p, p + 34.345);
                return frac(p.x * p.y);
            }

            float valueNoise (float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm (float2 p)
            {
                float sum = 0.0;
                float amp = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    sum += valueNoise(p) * amp;
                    p = p * 2.03 + 17.1;
                    amp *= 0.5;
                }
                return sum / 0.9375;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float3 sunDir = normalize(_SunDirection.xyz);
                float y = dir.y;

                // 1. 漸層：地平線（霧的顏色）→ 中段 → 天頂
                float midT = smoothstep(_HorizonHeight, 0.32, y);
                float topT = smoothstep(0.22, 0.85, y);
                float3 col = lerp(_HorizonColor.rgb, _MidColor.rgb, midT);
                col = lerp(col, _ZenithColor.rgb, topT);

                // 2. 太陽：大光暈＋乾淨的圓盤（地平線霧帶裡會淡掉）
                float sunDot = saturate(dot(dir, sunDir));
                float above = smoothstep(_HorizonHeight * 0.5, _HorizonHeight * 1.5, y);
                float glow = pow(sunDot, 10.0) * 0.28 + pow(sunDot, 90.0) * 0.35;
                col = lerp(col, _SunColor.rgb, saturate(glow) * above);
                float angle = acos(min(sunDot, 0.99999));
                float disc = 1.0 - smoothstep(_SunSize, _SunSize * 1.18, angle);
                col = lerp(col, lerp(_SunColor.rgb, float3(1, 1, 1), 0.55), disc * above);

                // 3. 雲：兩層色塊（亮面、暗面），邊緣微軟，靠近地平線淡掉
                if (y > 0.02)
                {
                    float2 uv = dir.xz / (y + 0.22) * _CloudScale;
                    uv += _Time.y * _CloudSpeed * float2(1.0, 0.35);
                    float n = fbm(uv * 1.6);
                    float threshold = 1.0 - _CloudAmount;
                    float cover = smoothstep(threshold, threshold + 0.07, n);
                    float lit = smoothstep(threshold + 0.06, threshold + 0.12, n);
                    float3 cloud = lerp(_CloudLight.rgb, _CloudDark.rgb, lit * 0.6);
                    float fade = smoothstep(_HorizonHeight, _HorizonHeight + 0.2, y);
                    col = lerp(col, cloud, cover * fade * 0.8);
                }

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
