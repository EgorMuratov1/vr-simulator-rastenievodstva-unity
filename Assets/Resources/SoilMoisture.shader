Shader "Gardening/Soil Moisture"
{
    SubShader
    {
        Tags { "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Blend DstColor Zero
            ColorMask RGB
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct Input
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half wetness : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Output, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.wetness = v.color.a;
                return o;
            }
            fixed4 frag(Output i) : SV_Target
            {
                // Warp the soft edge slightly so a wet patch follows an uneven outline.
                float2 p = i.uv;
                p.x += .09 * p.y * p.y;
                p.y += .07 * p.x * p.x;
                half radius = lerp(.48, .96, i.wetness);
                half mask = 1 - smoothstep(.22 * radius * radius, radius * radius, dot(p,p));
                half strength = sqrt(i.wetness) * mask;
                half3 wet = half3(.52, .46, .41);
                #ifndef UNITY_COLORSPACE_GAMMA
                    wet = GammaToLinearSpace(wet);
                #endif
                return fixed4(lerp(half3(1,1,1), wet, strength), 1);
            }
            ENDCG
        }
    }
}

