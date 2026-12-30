// Tia nang xien tu tren xuong, lung linh nhe (NightSky). Nhan sang len mau goc nen mau van tuoi, khong bi duc nhu suong.
Shader "PanPastry/SkyRays"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Noise ("Noise", 2D) = "gray" {}
        _Tint ("Sun (linear)", Vector) = (0,0,0,0)
        [HideInInspector] _Src ("Src", Float) = 2
        [HideInInspector] _Dst ("Dst", Float) = 1
        _View ("Top y, bottom y, pivot y, slope", Vector) = (5.4,-5.4,0,0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off
        ZWrite Off
        Blend [_Src] [_Dst]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float2 w : TEXCOORD0; };

            sampler2D _Noise;
            float4 _Tint, _View;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.w = mul(unity_ObjectToWorld, v.vertex).xy;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float t = saturate((i.w.y - _View.y) / (_View.x - _View.y));
                float x = i.w.x + (i.w.y - _View.z) * _View.w;
                float a = tex2D(_Noise, float2(x * 0.045 + _Time.y * 0.0035, 0.21)).r;
                float b = tex2D(_Noise, float2(x * 0.115 - _Time.y * 0.006, 0.67)).r;
                float ray = smoothstep(0.44, 0.76, a * 0.55 + b * 0.45);
                return float4(_Tint.rgb * (ray * lerp(0.3, 1.0, t) + 0.12 * t), 0.0);
            }
            ENDCG
        }
    }
}
