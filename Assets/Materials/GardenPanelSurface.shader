Shader "Greenhouse/UI/Rounded Surface"
{
    Properties
    {
        [PerRendererData] _MainTex ("Surface tint", 2D) = "white" {}
        _StencilComp ("Stencil comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil operation", Float) = 0
        _StencilWriteMask ("Stencil write mask", Float) = 255
        _StencilReadMask ("Stencil read mask", Float) = 255
        _ColorMask ("Color mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Alpha clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Stencil
        {
            Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp]
            ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]
        }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 rect : TEXCOORD1;
                float4 style : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 rect : TEXCOORD1;
                float3 style : TEXCOORD2;
                float2 localPos : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.localPos = v.vertex.xy;
                o.color = v.color;
                o.uv = v.uv;
                o.rect = v.rect;
                o.style = v.style.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float radius = max(i.style.x, .0001);
                float2 edge = abs(i.rect.xy) - (i.rect.zw - radius);
                float distance = max(edge.x, edge.y) - radius;
                if (min(edge.x, edge.y) > 0)
                {
                    float2 p = edge / radius;
                    // A cubic superellipse joins straight sides with continuous curvature.
                    // Thumb circles and track caps use a Euclidean arc.
                    float contour = i.style.y > .5 ? pow(dot(p * p, p), 1.0 / 3.0) : length(p);
                    distance = (contour - 1.0) * radius;
                }
                float aa = max(fwidth(distance), .001);
                fixed4 col = tex2D(_MainTex, i.uv) * i.color;
                float rim = saturate(.5 + (distance + 1.0) / aa) * i.style.z;
                float light = saturate(.55 + .3 * i.rect.y / i.rect.w - .14 * i.rect.x / i.rect.z);
                col.rgb = lerp(col.rgb, 1.0, rim * (.04 + .14 * light));
                col.a *= saturate(.5 - distance / aa);
                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.localPos, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - .001);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
