Shader "Hidden/Pepeyo/ModScreenFx"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _Tint;
            float _Gray, _Invert, _Glitch, _Bloom, _Poster, _Pixel;

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                if (_Pixel > 1) { float2 cells = _MainTex_TexelSize.zw / _Pixel; uv = (floor(uv * cells) + 0.5) / cells; }
                float t = floor(_Time.y * 12);
                float n = frac(sin(floor(uv.y * 24) * 12.9898 + t * 78.233) * 43758.5453);
                uv.x += step(0.8, n) * (n - 0.9) * _Glitch * 0.4;
                float s = _Glitch * 0.012;
                float3 c = float3(tex2D(_MainTex, uv + float2(s, 0)).r, tex2D(_MainTex, uv).g, tex2D(_MainTex, uv - float2(s, 0)).b);
                if (_Bloom > 0)
                {
                    float3 glow = 0;
                    for (int x = -2; x <= 2; x++)
                        for (int y = -2; y <= 2; y++)
                            glow += max(tex2D(_MainTex, uv + float2(x, y) * _MainTex_TexelSize.xy * 4).rgb - 0.6, 0);
                    c += glow / 25 * _Bloom * 3;
                }
                c = lerp(c, dot(c, float3(0.299, 0.587, 0.114)).xxx, saturate(_Gray));
                c = lerp(c, 1 - c, saturate(_Invert));
                if (_Poster > 1) c = floor(c * _Poster) / _Poster;
                c = lerp(c, c * _Tint.rgb, _Tint.a);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
