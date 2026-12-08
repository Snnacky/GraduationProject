Shader "AccessMaze/VisionCone"
{
    Properties
    {
        _Color ("Base Fill Color", Color) = (1.0, 0.56, 0.16, 0.24)
        _AlertColor ("Alert Fill Color", Color) = (1.0, 0.20, 0.16, 0.34)
        _AlertLevel ("Alert Level", Range(0, 1)) = 0
        _RadialFalloff ("Radial Falloff", Range(0.2, 2.5)) = 0.85
        _EdgeGlow ("Side Edge Glow", Range(0, 1)) = 0.38
        _RimGlow ("Outer / Occluder Rim", Range(0, 1)) = 0.45
        _ScanSpeed ("Scan Wave Speed", Range(0, 3)) = 0.65
        _ScanDensity ("Scan Wave Density", Range(1, 16)) = 5.0
        _ScanStrength ("Scan Wave Strength", Range(0, 0.5)) = 0.14
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Universal2D"
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _AlertColor;
                half _AlertLevel;
                half _RadialFalloff;
                half _EdgeGlow;
                half _RimGlow;
                half _ScanSpeed;
                half _ScanDensity;
                half _ScanStrength;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv0 = input.uv0;
                output.uv1 = input.uv1;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // uv0.x = 归一化径向距离 (0..1), uv0.y = 扇面横向位置 (0..1)
                // uv1.x = 遮挡命中标记 (0..1), uv1.y = 顶点是否为外周边界 (0 在原点, 1 在外沿)
                half radius = saturate(input.uv0.x);
                half angleT = saturate(input.uv0.y);
                half perimeter = saturate(input.uv1.y);
                half hitWeight = saturate(input.uv1.x);

                // 径向由近及远柔和衰减，但在镜头极近处保持干净、远端保持清晰可读
                half radialFade = lerp(1.0h, 0.42h, pow(radius, _RadialFalloff));

                // 两侧扇形边缘柔和提亮
                half sideDist = min(angleT, 1.0h - angleT);
                half sideEdge = (1.0h - smoothstep(0.0h, 0.045h, sideDist)) * _EdgeGlow;

                // 远端弧线与障碍物接触边缘轻微高亮，强化真实投影边界感
                half rimBand = smoothstep(0.92h, 1.0h, perimeter);
                half rimBoost = rimBand * _RimGlow * lerp(0.75h, 1.35h, hitWeight);

                // 细微向外推进的监控扫描波（暂停时 _Time.y 静止）
                half wavePhase = frac(radius * _ScanDensity - _Time.y * _ScanSpeed);
                half scanWave = smoothstep(0.82h, 0.96h, wavePhase) * (1.0h - smoothstep(0.96h, 1.0h, wavePhase));
                half scanBoost = scanWave * _ScanStrength * (1.0h + _AlertLevel * 0.8h);

                half4 baseCol = _Color * input.color;
                half3 rgb = baseCol.rgb * (1.0h + rimBoost * 0.45h + sideEdge * 0.35h + scanBoost * 0.9h);
                half alpha = saturate(baseCol.a * (radialFade + sideEdge * 0.65h + rimBoost * 0.85h + scanBoost));
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/2D/Sprite-Unlit-Default"
}
