Shader "DigAdventure/UI/GuideSpotlight"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
        _Darkness ("Darkness", Range(0,1)) = .48
        _Radius ("Corner Radius", Float) = 90
        _Softness ("Edge Softness", Float) = 140
        _Viewport ("Viewport Size", Vector) = (1080,1920,0,0)
        _Hole0 ("Hole 0", Vector) = (0,0,0,0)
        _Hole1 ("Hole 1", Vector) = (0,0,0,0)
        _Hole2 ("Hole 2", Vector) = (0,0,0,0)
        _Hole3 ("Hole 3", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata_t { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 worldPosition : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            fixed4 _Color;
            float4 _ClipRect, _Viewport, _Hole0, _Hole1, _Hole2, _Hole3;
            float _Darkness, _Radius, _Softness;
            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }
            float holeDistance(float2 p, float4 hole)
            {
                float2 halfSize = hole.zw * .5;
                float radius = min(_Radius, min(halfSize.x, halfSize.y));
                float2 q = abs(p - hole.xy) - halfSize + radius;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
                return hole.z > 0.0 && hole.w > 0.0 ? d : 100000.0;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv * _Viewport.xy;
                float d = min(min(holeDistance(p, _Hole0), holeDistance(p, _Hole1)),
                              min(holeDistance(p, _Hole2), holeDistance(p, _Hole3)));
                fixed4 result = fixed4(0, 0, 0, _Darkness * smoothstep(0.0, max(_Softness, .001), d)) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                result.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a - 0.001);
                #endif
                return result;
            }
            ENDCG
        }
    }
}
