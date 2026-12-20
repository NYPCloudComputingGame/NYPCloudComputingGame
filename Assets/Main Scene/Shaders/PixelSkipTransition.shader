Shader "UI/Pixel Skip Wipe"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Progress ("Progress (0=open, 1=closed, 2=open)", Range(0, 2)) = 0
        _FillColor ("Fill Color", Color) = (0.043, 0.059, 0.110, 1)
        _MidColor ("Mid Blue", Color) = (0.110, 0.169, 0.329, 1)
        _CyanColor ("Cyan Accent", Color) = (0.231, 0.831, 1.000, 1)
        _EdgeColor ("Amber Edge", Color) = (0.961, 0.753, 0.290, 1)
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
            fixed4 _MidColor;
            fixed4 _CyanColor;
            fixed4 _EdgeColor;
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

            // classic 4x4 bayer ordered dithering threshold for authentic pixel art dissolve
            float bayer4x4(float2 p)
            {
                int x = int(fmod(p.x, 4.0));
                int y = int(fmod(p.y, 4.0));
                int idx = y * 4 + x;
                if (idx == 0)  return 0.0 / 16.0;
                if (idx == 1)  return 8.0 / 16.0;
                if (idx == 2)  return 2.0 / 16.0;
                if (idx == 3)  return 10.0 / 16.0;
                if (idx == 4)  return 12.0 / 16.0;
                if (idx == 5)  return 4.0 / 16.0;
                if (idx == 6)  return 14.0 / 16.0;
                if (idx == 7)  return 6.0 / 16.0;
                if (idx == 8)  return 3.0 / 16.0;
                if (idx == 9)  return 11.0 / 16.0;
                if (idx == 10) return 1.0 / 16.0;
                if (idx == 11) return 9.0 / 16.0;
                if (idx == 12) return 15.0 / 16.0;
                if (idx == 13) return 7.0 / 16.0;
                if (idx == 14) return 13.0 / 16.0;
                return 5.0 / 16.0;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (_Progress <= 0.001 || _Progress >= 1.999)
                    return fixed4(0, 0, 0, 0);

                // snap coordinates to square virtual pixels
                float resY = max(_PixelRes.y, 90.0);
                float resX = floor(resY * max(_CanvasAspect, 1.0));
                float2 pix = floor(i.uv * float2(resX, resY));
                float2 uv = (pix + 0.5) / float2(resX, resY);

                // quantize into crisp 6x6 pixel mosaic cells for chunky pixel art wave
                float2 cell = floor(pix / 6.0);
                float2 cellUV = (cell + 0.5) / (float2(resX, resY) / 6.0);

                // diagonal wave front plus tiny per cell checkerboard stagger
                float diag = cellUV.x * 0.68 + (1.0 - cellUV.y) * 0.32;
                float checker = fmod(cell.x + cell.y, 2.0) * 0.045;
                float dither = bayer4x4(pix) * 0.11;

                // subtle pixel art blueprint cross grid inside covered navy fill
                float gx = fmod(pix.x, 12.0);
                float gy = fmod(pix.y, 12.0);
                float crossDot = step(abs(gx - 6.0), 0.5) * step(abs(gy - 6.0), 1.5)
                               + step(abs(gy - 6.0), 0.5) * step(abs(gx - 6.0), 1.5);
                crossDot = saturate(crossDot);
                float diagStripe = step(fmod(pix.x + pix.y, 24.0), 0.5);
                fixed3 bgPattern = lerp(_FillColor.rgb, _MidColor.rgb, crossDot * 0.45 + diagStripe * 0.16);

                float dist;
                if (_Progress <= 1.0)
                {
                    float front = _Progress * 1.38 - 0.14;
                    dist = front - (diag + checker + dither);
                }
                else
                {
                    float p = _Progress - 1.0;
                    float front = p * 1.38 - 0.14;
                    dist = (diag + checker + dither) - front;
                }

                if (dist < 0.0)
                    return fixed4(0, 0, 0, 0);

                // multi tone retro pixel art wave edge from cream to amber to cyan to slate navy
                fixed3 col = bgPattern;
                if (dist < 0.032)
                    col = fixed3(0.99, 0.96, 0.88);
                else if (dist < 0.075)
                    col = _EdgeColor.rgb;
                else if (dist < 0.125)
                    col = _CyanColor.rgb;
                else if (dist < 0.19)
                    col = lerp(_MidColor.rgb, bgPattern, step(0.5, bayer4x4(pix)));

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
