// Nhan mau canh theo gio trong ngay + bong may troi cham + toi da 6 den soi lai mau that (NightSky).
Shader "PanPastry/SkyMul"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Noise ("Noise", 2D) = "gray" {}
        _Tint ("Tint (linear)", Vector) = (1,1,1,1)
        _Cloud ("Cloud shadow", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off
        ZWrite Off
        Blend DstColor Zero

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float2 w : TEXCOORD0; };

            sampler2D _Noise;
            float4 _Tint;
            float _Cloud;
            float4 _LampColor;
            float4 _Lamps[6]; // x, y, 1/ban kinh ngang, 1/ban kinh doc

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.w = mul(unity_ObjectToWorld, v.vertex).xy;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float n = tex2D(_Noise, i.w * 0.05 + _Time.y * float2(0.006, 0.0015)).r;
                float s = smoothstep(0.52, 0.76, n) * _Cloud;
                float3 light = _Tint.rgb * (1.0 - s * float3(1.0, 0.9, 0.72));
                for (int k = 0; k < 6; k++)
                {
                    float a = saturate(1.0 - length((i.w - _Lamps[k].xy) * _Lamps[k].zw));
                    light += _LampColor.rgb * (a * a * (3.0 - 2.0 * a));
                }
                return float4(saturate(light), 1.0);
            }
            ENDCG
        }
    }
}
