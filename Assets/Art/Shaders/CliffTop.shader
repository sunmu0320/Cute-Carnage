// Cliff plateau top: grass and gravel projected in world XZ (same tile sizes as the terrain layers),
// mixed by world-space noise patches. Lit by URP like the terrain.
Shader "Cute Carnage/Cliff Top"
{
    Properties
    {
        [NoScaleOffset] _GrassTex ("Grass", 2D) = "white" {}
        _GrassTile ("Grass Tile Size (m)", Float) = 20
        [NoScaleOffset] _GravelTex ("Gravel", 2D) = "white" {}
        _GravelTile ("Gravel Tile Size (m)", Float) = 4
        _GravelAmount ("Gravel Amount", Range(0, 1)) = 0.3
        _GravelPatchSize ("Gravel Patch Size (m)", Float) = 6
        _GravelSoftness ("Gravel Edge Softness", Range(0.01, 0.5)) = 0.08
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.05
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_GrassTex);  SAMPLER(sampler_GrassTex);
            TEXTURE2D(_GravelTex); SAMPLER(sampler_GravelTex);

            CBUFFER_START(UnityPerMaterial)
                float _GrassTile;
                float _GravelTile;
                float _GravelAmount;
                float _GravelPatchSize;
                float _GravelSoftness;
                half4 _Tint;
                half _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + 1), u.x), u.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float2 xz = i.positionWS.xz;
                half3 grass = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, xz / _GrassTile).rgb;
                half3 gravel = SAMPLE_TEXTURE2D(_GravelTex, sampler_GravelTex, xz / _GravelTile).rgb;

                float2 p = xz / max(_GravelPatchSize, 0.01);
                float n = ValueNoise(p) * 0.6 + ValueNoise(p * 2.13 + 17.0) * 0.3 + ValueNoise(p * 4.37 + 43.0) * 0.1;
                float threshold = 1.0 - _GravelAmount;
                float mask = smoothstep(threshold - _GravelSoftness, threshold + _GravelSoftness, n);

                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(grass, gravel, mask) * _Tint.rgb;
                s.alpha = 1;
                s.smoothness = _Smoothness;
                s.occlusion = 1;

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = normalize(i.normalWS);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.fogCoord = i.fogFactor;
                d.bakedGI = SampleSH(d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(d, s);
                color.rgb = MixFog(color.rgb, d.fogCoord);
                return color;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
}
