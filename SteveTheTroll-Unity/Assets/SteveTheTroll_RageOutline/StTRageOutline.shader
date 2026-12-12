// The red outline of a raging troll (user 2026-12-12: like the outline FocusFollowedPlayer draws around the followed player).
// Same technique as FocusFollowedPlayer/Outline: // One shader, two materials (created in code):
//  - Mask: _Width=0, Cull Back, writes stencil, no color.
//  - Hull: _Width>0, Cull Front, draws only where stencil is not set (outline ring).
Shader "SteveTheTroll/RageOutline"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0, 1, 1, 1)
        _Width ("Width (px)", Float) = 2
        [HideInInspector] _Cull ("Cull", Float) = 1
        [HideInInspector] _ZTest ("ZTest", Float) = 8
        [HideInInspector] _StencilComp ("Stencil Comp", Float) = 6
        [HideInInspector] _StencilOp ("Stencil Op", Float) = 0
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent+100" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull [_Cull]
            ZWrite Off
            ZTest [_ZTest]
            Offset -1, -1
            Blend One Zero
            ColorMask [_ColorMask]
            Stencil
            {
                Ref 64
                ReadMask 64
                WriteMask 64
                Comp [_StencilComp]
                Pass [_StencilOp]
            }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Width;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
            };

            v2f vert (appdata v)
            {
                v2f o;
                float4 clip = UnityObjectToClipPos(v.vertex);
                float3 viewN = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
                float2 dir = TransformViewToProjection(viewN.xy);
                dir = dir / max(length(dir), 1e-5);
                // constant pixel width: offset in NDC * w
                clip.xy += dir * (_Width * 2.0 / _ScreenParams.xy) * clip.w;
                o.pos = clip;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                return _Color;
            }
            ENDCG
        }
    }
    Fallback Off
}
