Shader "Keshipin/UiGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Shape ("Shape 0 squircle 1 circle 2 capsule", Float) = 0
        _Corner ("Corner", Float) = 28
        _Exponent ("Squircle exponent", Float) = 4.6
        _Rim ("Rim", Float) = 0.18
        _Press ("Press", Float) = 0
        _Size ("Size", Vector) = (1,1,0,0)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            float _Shape;
            float _Corner;
            float _Exponent;
            float _Rim;
            float _Press;
            float4 _Size;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            float ShapeDistance(float2 p, float2 halfSize)
            {
                float minHalf = min(halfSize.x, halfSize.y);
                if (_Shape > 0.5 && _Shape < 1.5)
                {
                    return length(p) - minHalf;
                }

                float capsule = step(1.5, _Shape);
                float exponent = lerp(max(_Exponent, 2.0), 2.0, capsule);
                float r = lerp(min(_Corner, minHalf), minHalf, capsule);
                float2 q = abs(p) - (halfSize - r);
                float2 m = max(q, 1e-4);
                float outside = pow(pow(m.x, exponent) + pow(m.y, exponent), 1.0 / exponent);
                return outside + min(max(q.x, q.y), 0.0) - r;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 size = max(_Size.xy, float2(1.0, 1.0));
                float2 p = (IN.texcoord - 0.5) * size;
                float d = ShapeDistance(p, size * 0.5 - 1.0);
                float aa = max(fwidth(d), 0.5);
                float mask = 1.0 - smoothstep(-aa, aa, d);

                half4 color = IN.color;
                float inset = max(-d, 0.0);
                float stroke = 1.0 - smoothstep(1.0, 1.5 + aa * 1.5, inset);
                float2 dir = normalize(p / (size * 0.5) + 1e-4);
                float lightSide = 0.45 + 0.55 * pow(abs(dot(dir, normalize(float2(-0.6, 0.8)))), 2.0);
                float lens = exp(-inset / 10.0) * _Rim;
                float sheen = smoothstep(0.35, 1.0, IN.texcoord.y) * 0.08 * _Rim;
                float light = stroke * lightSide * min(_Rim * 1.8, 1.0) + lens * 0.3 * lightSide + sheen + _Press * 0.16;
                color.rgb = lerp(color.rgb, float3(1,1,1), saturate(light));
                color.a = saturate(color.a + light * 0.6 * step(0.001, _Rim + _Press)) * mask * _Color.a;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
