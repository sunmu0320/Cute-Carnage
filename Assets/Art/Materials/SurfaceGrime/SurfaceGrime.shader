// Dirt drawn over a second copy of a mesh: multiplies what is already there, so clean areas stay exactly as they were.
// The pattern comes from world position, so repeated modules never show the same stain.
Shader "CuteCarnage/SurfaceGrime"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (R broad, G fine)", 2D) = "gray" {}
        _Tint ("Dirt colour", Color) = (0.68, 0.62, 0.53, 1)
        _CoreTint ("Heavy dirt colour", Color) = (0.52, 0.43, 0.34, 1)
        _Coverage ("Coverage", Range(0, 1)) = 0.35
        _Strength ("Strength", Range(0, 1)) = 0.8
        _Size ("Largest patch (m)", Float) = 7
        _Splash ("Extra dirt near the ground", Range(0, 1)) = 0.3
        _SplashHeight ("Ground dirt height (m)", Float) = 0.6
        _Streaks ("Drips on vertical faces", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-150" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _CoreTint;
                half _Coverage, _Strength, _Splash, _Streaks;
                float _Size, _SplashHeight;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half fog : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half2 Noise(float2 uv) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, uv).rg; }

            half Field(float2 p)
            {
                // The two scales do not divide each other, so the sum does not visibly repeat.
                float2 q = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8);
                half2 a = Noise(p / (_Size * 2.3)), b = Noise(q / (_Size * 0.71));
                return a.r * 0.58h + b.r * 0.35h + b.g * 0.07h;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                half3 w = pow(abs(normalize(i.normalWS)), 4);
                w /= w.x + w.y + w.z;
                half field = Field(p.zy + 17.3) * w.x + Field(p.xz) * w.y + Field(p.xy + 41.9) * w.z;

                half vertical = 1 - w.y;
                half ground = saturate(1 - p.y / _SplashHeight) * vertical * _Splash;
                half along = w.x > w.z ? p.z : p.x;
                half drip = Noise(float2(along / 2.7, p.y / 19)).r * 0.6h + Noise(float2(along / 1.1 + 0.37, p.y / 13)).g * 0.4h;
                drip = smoothstep(0.62h, 0.82h, drip) * vertical * _Streaks;

                // The weighted sum sits in about 0.2..0.8; remap so _Coverage reads as a rough share of the surface.
                half cut = lerp(0.78h, 0.30h, saturate(_Coverage + ground));
                half dirt = smoothstep(cut - 0.04h, cut + 0.17h, field);
                half core = smoothstep(cut + 0.14h, cut + 0.26h, field);
                half3 c = lerp(half3(1, 1, 1), _Tint.rgb, saturate(max(dirt, drip) + ground * 0.4h) * _Strength);
                c *= lerp(half3(1, 1, 1), _CoreTint.rgb / max(_Tint.rgb, 0.01h), core * _Strength);
                return half4(MixFogColor(c, half3(1, 1, 1), i.fog), 1);
            }
            ENDHLSL
        }
    }
}
