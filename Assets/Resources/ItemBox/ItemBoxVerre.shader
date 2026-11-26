// DeVinci Kart - verre irisé de la boîte à objets façon Mario Kart 8.
// Cube de verre translucide : reflet arc-en-ciel qui défile, bord plus opaque (Fresnel),
// motif à pois, reflet spéculaire de la lumière principale. Deux passes (faces arrière puis avant)
// pour voir l'intérieur du cube à travers le verre. Compatible VR (single-pass instanced).
Shader "DeVinciKart/ItemBoxVerre"
{
    Properties
    {
        _ColorA ("Couleur A (cyan)", Color) = (0.15, 0.85, 1, 1)
        _ColorB ("Couleur B (magenta)", Color) = (1, 0.3, 0.85, 1)
        _Alpha ("Opacité au centre", Range(0, 1)) = 0.28
        _RimPower ("Finesse du bord", Range(0.5, 8)) = 2.2
        _Rainbow ("Part d'arc-en-ciel", Range(0, 1)) = 0.6
        _HueSpeed ("Vitesse de l'arc-en-ciel", Float) = 0.18
        _DotScale ("Pois par face", Float) = 4
        _Brightness ("Luminosité", Float) = 1.35
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ColorA, _ColorB;
            half _Alpha, _RimPower, _Rainbow, _HueSpeed, _DotScale, _Brightness;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float3 positionWS : TEXCOORD2;
            float3 positionOS : TEXCOORD3;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
            o.positionCS = p.positionCS;
            o.positionWS = p.positionWS;
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.positionOS = v.positionOS.xyz;
            o.uv = v.uv;
            return o;
        }

        half3 Hue(half h)
        {
            half3 k = saturate(abs(frac(h + half3(0, 2.0 / 3.0, 1.0 / 3.0)) * 6 - 3) - 1);
            return k;
        }

        half4 Shade(Varyings i, half side)
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float3 n = normalize(i.normalWS) * side;
            float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
            half ndv = saturate(abs(dot(n, v)));
            half fres = pow(1 - ndv, _RimPower);
            float t = _Time.y;

            // Teinte de base : cyan <-> magenta qui ondule, mélangée à un arc-en-ciel qui défile.
            half wave = 0.5 + 0.5 * sin(t * 1.3 + i.positionOS.y * 3.0 + i.positionOS.x * 2.0);
            half3 baseCol = lerp(_ColorA.rgb, _ColorB.rgb, wave);
            half hue = frac(dot(i.positionOS, float3(0.55, 0.8, 0.35)) * 0.9 + t * _HueSpeed + fres * 0.6);
            half3 rainbow = lerp(Hue(hue), 1, 0.25);
            half3 col = lerp(baseCol, rainbow, _Rainbow);

            // Pois : grille décalée une rangée sur deux, sur chaque face.
            float2 g = i.uv * _DotScale;
            g.x += step(1, fmod(floor(g.y), 2)) * 0.5;
            half d = length(frac(g) - 0.5);
            half dots = 1 - smoothstep(0.17, 0.22, d);

            // Reflet de la lumière principale.
            Light light = GetMainLight();
            float3 h = normalize(light.direction + v);
            half spec = pow(saturate(dot(n, h)), 70) * 1.6;
            // Petit liseré blanc au bord
            half edge = smoothstep(0.55, 0.95, fres);

            half3 c = col * (0.45 + 1.1 * fres) + dots * lerp(rainbow, 1, 0.5) * 0.55 + spec + edge * 0.35;
            half a = saturate(_Alpha + fres * 0.6 + dots * 0.22 + spec + edge * 0.2);
            return half4(c * _Brightness, a);
        }
        ENDHLSL

        // Faces arrière (intérieur du cube, vu à travers le verre), plus discrètes.
        Pass
        {
            Name "VerreArriere"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(Varyings i) : SV_Target { half4 c = Shade(i, -1); c.a *= 0.55; c.rgb *= 0.7; return c; }
            ENDHLSL
        }

        // Faces avant.
        Pass
        {
            Name "VerreAvant"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            half4 Frag(Varyings i) : SV_Target { return Shade(i, 1); }
            ENDHLSL
        }
    }
    FallBack Off
}
