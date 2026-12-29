// Trodden dirt path drawn over the flat terrain. The mask stores distance to the path edge, so a small texture still
// gives a crisp edge; noise in world space makes that edge irregular. R distance (+-2 m), G wear, B opacity.
Shader "CuteCarnage/DirtPath"
{
    Properties
    {
        [NoScaleOffset] _Mask ("Path mask", 2D) = "black" {}
        _Area ("Mask area: min x, min z, size x, size z", Vector) = (0, 0, 1, 1)
        [NoScaleOffset] _Dirt ("Dirt", 2D) = "gray" {}
        _Tile ("Dirt tile (m)", Float) = 6
        [NoScaleOffset] _Noise ("Noise (R broad, G fine)", 2D) = "gray" {}
        _Worn ("Middle tint", Color) = (1.08, 1.13, 1.2, 1)
        _Edge ("Edge tint", Color) = (0.84, 0.84, 0.8, 1)
        _Rim ("Dry grass colour", Color) = (0.36, 0.33, 0.14, 1)
        _RimWidth ("Dry grass width (m)", Range(0, 1.5)) = 0.6
        _RimStrength ("Dry grass strength", Range(0, 1)) = 0.6
        _Rough ("Edge roughness (m)", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-200" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            TEXTURE2D(_Dirt); SAMPLER(sampler_Dirt);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Area;
                half4 _Worn, _Edge, _Rim;
                float _Tile;
                half _RimWidth, _RimStrength, _Rough;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half fog : TEXCOORD1; };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                half3 m = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, (p - _Area.xy) / _Area.zw).rgb;
                half2 broad = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p / 9.7).rg;
                half2 fine = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) / 3.1).rg;
                half n = broad.r * 0.45h + fine.r * 0.35h + fine.g * 0.2h - 0.5h;

                half d = (m.r - 0.5h) * 4 + n * _Rough * 2;
                half dirt = smoothstep(-0.07h, 0.1h, d);
                half rim = smoothstep(-_RimWidth, -0.02h, d + (fine.g - 0.5h) * 0.35h) * _RimStrength;
                clip(max(dirt, rim) * m.b - 0.01h);

                half3 soil = SAMPLE_TEXTURE2D(_Dirt, sampler_Dirt, p / _Tile).rgb;
                half worn = smoothstep(0.25h, 1.1h, d + n * 0.6h) * m.g;
                half3 c = soil * lerp(_Edge.rgb, half3(1, 1, 1), smoothstep(0.02h, 0.55h, d));
                c *= lerp(half3(1, 1, 1), _Worn.rgb, worn);
                half3 albedo = lerp(_Rim.rgb * (0.8h + fine.g * 0.4h), c, dirt);

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = half3(0, 1, 0);
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.bakedGI = SampleSH(input.normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.occlusion = 1;
                s.alpha = 1;
                half3 lit = UniversalFragmentPBR(input, s).rgb;
                return half4(MixFog(lit, i.fog), max(dirt, rim) * m.b);
            }
            ENDHLSL
        }
    }
}
