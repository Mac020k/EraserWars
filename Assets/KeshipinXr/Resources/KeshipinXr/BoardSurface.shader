Shader "Keshipin/BoardSurface"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white" {}
        _Shade ("Shading", Range(0,1)) = 0
        _Fresnel ("Edge glow", Range(0,1)) = 0
        _Cracks ("Ice cracks", Range(0,1)) = 0
        _VertexColor ("Use vertex color", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _ZWrite ("ZWrite", Float) = 1
        _ColorMask ("ColorMask", Float) = 15
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            ZWrite [_ZWrite]
            Cull [_Cull]
            ColorMask [_ColorMask]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 world : TEXCOORD2;
                float3 local : TEXCOORD3;
                fixed4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _BaseColor;
            float _Shade;
            float _Fresnel;
            float _Cracks;
            float _VertexColor;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.local = v.vertex.xyz;
                o.color = lerp(fixed4(1,1,1,1), v.color, _VertexColor);
                return o;
            }

            float2 Hash(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float CrackDistance(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                float d1 = 8.0;
                float d2 = 8.0;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y);
                        float d = length(g + Hash(cell + g) - f);
                        if (d < d1) { d2 = d1; d1 = d; }
                        else if (d < d2) { d2 = d; }
                    }
                }
                return d2 - d1;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                fixed4 c = tex2D(_MainTex, i.uv) * _BaseColor * i.color;
                float3 n = normalize(i.normal + float3(0, 1e-4, 0));
                float light = saturate(dot(n, normalize(float3(0.35, 1.0, -0.45))) * 0.5 + 0.5);
                c.rgb *= lerp(1.0, 0.45 + 0.6 * light, _Shade);
                float edge = 1.0 - saturate(abs(dot(n, normalize(_WorldSpaceCameraPos - i.world))));
                edge = edge * edge * _Fresnel;
                c.rgb += edge * 0.5;
                c.a = saturate(c.a + edge * 0.5);
                if (_Cracks > 0.0)
                {
                    float crack = (1.0 - smoothstep(0.02, 0.12, CrackDistance(i.local.xz * 38.0))) * _Cracks;
                    c.rgb = lerp(c.rgb, float3(1,1,1), crack);
                    c.a = saturate(c.a + crack * 0.4);
                }
                return c;
            }
            ENDCG
        }
    }
}
