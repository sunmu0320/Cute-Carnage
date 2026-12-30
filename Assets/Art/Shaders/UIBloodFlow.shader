// UI blood that flows: texture R = shading (rim, body, glint), G = when the flow gets there (0-1), A = shape.
// The Image's alpha is the flow progress (0 = nothing yet, 1 = all of it), so no material instance is needed.
Shader "UI/BloodFlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Rim ("Rim", Color) = (0.314, 0.012, 0.024, 1)
        _Body ("Body", Color) = (0.675, 0.055, 0.063, 1)
        _Glint ("Glint", Color) = (1, 0.47, 0.43, 1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; float progress : TEXCOORD1; float2 uv : TEXCOORD0; };
            sampler2D _MainTex;
            fixed4 _Rim, _Body, _Glint;
            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.progress = v.color.a;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                float ahead = i.progress - t.g;
                fixed3 c = t.r < 0.6 ? lerp(_Rim.rgb, _Body.rgb, t.r / 0.6) : lerp(_Body.rgb, _Glint.rgb, (t.r - 0.6) / 0.4);
                return fixed4(c, t.a * saturate(ahead / 0.012));
            }
            ENDCG
        }
    }
}
