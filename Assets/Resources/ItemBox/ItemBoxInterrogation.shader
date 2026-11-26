// DeVinci Kart - « ? » lumineux au centre de la boîte à objets façon Mario Kart 8.
// Blanc avec un léger reflet arc-en-ciel et une pulsation. Rendu juste avant le verre
// (file Transparent-10, écrit la profondeur) : pas affecté par le depth priming de l'URP.
Shader "DeVinciKart/ItemBoxInterrogation"
{
    Properties
    {
        _Color ("Couleur", Color) = (1, 1, 1, 1)
        _Rainbow ("Reflet arc-en-ciel", Range(0, 1)) = 0.3
        _Glow ("Éclat", Float) = 1.5
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "RenderType" = "Opaque" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Interrogation"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Rainbow, _Glow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 positionOS : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half ndv = saturate(dot(n, v));
                half h = frac(i.positionOS.y * 0.8 + _Time.y * 0.35);
                half3 rainbow = saturate(abs(frac(h + half3(0, 2.0 / 3.0, 1.0 / 3.0)) * 6 - 3) - 1);
                half3 c = lerp(_Color.rgb, rainbow, _Rainbow * (1 - ndv * 0.6));
                half pulse = 0.85 + 0.15 * sin(_Time.y * 4.0);
                return half4(c * (0.55 + 0.45 * ndv) * _Glow * pulse, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
