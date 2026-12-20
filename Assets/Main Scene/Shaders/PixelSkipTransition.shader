Shader "UI/Pixel Skip Wipe"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Progress ("Progress (0=open, 1=closed, 2=open)", Range(0, 2)) = 0
        _FillColor ("Fill Color", Color) = (0.043, 0.059, 0.110, 1)
        _EdgeColor ("Edge Highlight", Color) = (0.961, 0.753, 0.290, 1)
        _BandCount ("Horizontal Bands", Float) = 10
        _PixelRes ("Virtual Pixel Res", Vector) = (320, 180, 0, 0)
        [HideInInspector] _CanvasAspect ("Canvas Aspect", Float) = 1.777778
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "False" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Progress;
            fixed4 _FillColor;
            fixed4 _EdgeColor;
            float _BandCount;
            float4 _PixelRes;
            float _CanvasAspect;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (_Progress <= 0.001 || _Progress >= 1.999)
                    return fixed4(0, 0, 0, 0);

                // snap uv to virtual pixel grid for crisp retro shutter blinds
                float2 pixUV = (floor(i.uv * _PixelRes.xy) + 0.5) / _PixelRes.xy;
                float bands = max(_BandCount, 4.0);
                float bandIdx = floor(pixUV.y * bands);
                float bandFrac = frac(pixUV.y * bands);
                float dir = step(0.5, frac(bandIdx * 0.5));
                float sweepX = lerp(pixUV.x, 1.0 - pixUV.x, dir);
                float stagger = (bandIdx / bands) * 0.18;

                float edge;
                if (_Progress <= 1.0)
                {
                    edge = saturate((_Progress * 1.22) - stagger);
                    float covered = step(sweepX, edge);
                    if (covered < 0.5) return fixed4(0, 0, 0, 0);
                    float isRim = step(edge - 0.04, sweepX) * step(edge, 0.99);
                    fixed3 col = lerp(_FillColor.rgb, _EdgeColor.rgb, isRim);
                    return fixed4(col, 1.0);
                }
                else
                {
                    float p = _Progress - 1.0;
                    edge = saturate((p * 1.22) - stagger);
                    float covered = step(edge, sweepX);
                    if (covered < 0.5) return fixed4(0, 0, 0, 0);
                    float isRim = step(sweepX, edge + 0.04) * step(0.01, edge);
                    fixed3 col = lerp(_FillColor.rgb, _EdgeColor.rgb, isRim);
                    return fixed4(col, 1.0);
                }
            }
            ENDCG
        }
    }
}
