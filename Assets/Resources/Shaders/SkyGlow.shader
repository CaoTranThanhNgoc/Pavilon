// Dom sang cong mem: quang den, o nang qua cua so (xo nghieng bang _Skew), dom dom, bui phan (NightSky).
Shader "PanPastry/SkyGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Tint ("Light (linear)", Vector) = (0,0,0,0)
        _Skew ("Skew", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off
        ZWrite Off
        Blend OneMinusDstColor One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float a : TEXCOORD1; };

            sampler2D _MainTex;
            float4 _Tint;
            float _Skew;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.a = v.color.a;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                uv.x += (uv.y - 0.5) * _Skew;
                return float4(_Tint.rgb * (tex2D(_MainTex, uv).a * i.a), 0.0);
            }
            ENDCG
        }
    }
}
