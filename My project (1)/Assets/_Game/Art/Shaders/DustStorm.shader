// Клубящаяся пыль без тумана сцены: стена бури, пелена вокруг камеры и молния.
Shader "Game/Dust Storm"
{
    Properties
    {
        _Color("Цвет", Color) = (0.35, 0.23, 0.14, 1)
        _Alpha("Прозрачность", Range(0, 1)) = 1
        _Noise("Клубы", Range(0, 1)) = 1
        _Wall("Рваные края стены", Range(0, 1)) = 1
        _Scale("Размер клубов", Vector) = (9, 3, 0, 0)
        _Speed("Движение", Vector) = (0.03, -0.05, 0, 0)
        _Seed("Сдвиг узора", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Alpha;
                half _Noise;
                half _Wall;
                float4 _Scale;
                float4 _Speed;
                float _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Value(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float Clouds(float2 p)
            {
                float sum = 0.0;
                float weight = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    sum += Value(p) * weight;
                    p = p * 2.03 + 7.1;
                    weight *= 0.5;
                }
                return sum;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * _Scale.xy + _Seed + _Time.y * _Speed.xy * _Scale.xy;
                float cloud = Clouds(p + Clouds(p * 0.7 + _Time.y * 0.15) * 1.6);

                half3 color = _Color.rgb * lerp(1.0, 0.45 + cloud * 1.2, _Noise);
                // Низ стены плотный, верх рваный, бока растворяются.
                float top = smoothstep(0.0, 0.25, 0.92 - IN.uv.y + (cloud - 0.5) * 0.55);
                float sides = smoothstep(0.0, 0.18, min(IN.uv.x, 1.0 - IN.uv.x));
                float shape = lerp(1.0, top * sides, _Wall);
                return half4(color, saturate(_Alpha * _Color.a * shape));
            }
            ENDHLSL
        }
    }
}
