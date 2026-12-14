Shader "Custom/ScanPulse"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0, 0.9, 1, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 3
        _Intensity ("Intensity", Float) = 2
        _BaseFill ("Base Fill", Range(0, 0.5)) = 0.08
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ScanPulse"

            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Alpha;
                half _FresnelPower;
                half _Intensity;
                half _BaseFill;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                VertexPositionInputs pos =
                    GetVertexPositionInputs(IN.positionOS.xyz);

                OUT.positionCS = pos.positionCS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(pos.positionWS);

                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);

                // abs() so the inside of the sphere also glows
                float nv = abs(dot(n, v));
                float fresnel = pow(1.0 - nv, _FresnelPower);

                half a = saturate(fresnel + _BaseFill) * _Alpha;

                half3 col = _Color.rgb * _Intensity;

                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
