Shader "SunnySettlers/SunnyToySkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.36, 0.66, 0.90, 1)
        _HorizonColor ("Horizon Color", Color) = (1.0, 0.945, 0.816, 1)
        _GroundColor ("Ground Color", Color) = (0.32, 0.45, 0.25, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.94, 0.78, 1)
        _SunDir ("Sun Direction", Vector) = (0.5, 0.7, 0.3, 0)
        _SunSize ("Sun Disc Size", Range(0.01, 0.3)) = 0.085
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDir : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                float4 _SunDir;
                float _SunSize;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.viewDir = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.viewDir);
                float up = dir.y;
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(saturate(up), 0.55));
                sky = lerp(_GroundColor.rgb, sky, smoothstep(-0.22, 0.04, up));

                float3 sunDir = normalize(_SunDir.xyz);
                float sunDot = saturate(dot(dir, sunDir));
                float sunCore = smoothstep(1.0 - _SunSize * 0.08, 1.0 - _SunSize * 0.02, sunDot);
                float sunHalo = pow(sunDot, 22.0) * 0.45;
                sky += _SunColor.rgb * (sunCore * 1.4 + sunHalo);

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
