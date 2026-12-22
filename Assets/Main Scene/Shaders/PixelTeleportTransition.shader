Shader "UI/Pixel Teleport Wipe"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Progress ("Progress (0=open, 1=closed, 2=open)", Range(0, 2)) = 0
        _FillColor ("Fill Color", Color) = (0.043, 0.059, 0.110, 1)
        _EdgeColor ("Edge Highlight", Color) = (0.239, 0.863, 0.592, 1)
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

                // snap uv to virtual pixel grid for crisp pixel art ring
                float2 pixUV = (floor(i.uv * _PixelRes.xy) + 0.5) / _PixelRes.xy;
                float aspect = _CanvasAspect > 0.0 ? _CanvasAspect : (_ScreenParams.x / max(_ScreenParams.y, 1.0));

                float2 centered = pixUV - 0.5;
                centered.x *= aspect;
                float dist = length(centered);
                float maxDist = length(float2(0.5 * aspect, 0.5)) + 0.06;

                float radius;
                if (_Progress <= 1.0)
                {
                    // closing iris shrinks clear hole down to zero
                    radius = lerp(maxDist, 0.0, saturate(_Progress));
                }
                else
                {
                    // opening iris expands clear hole from zero to full screen
                    radius = lerp(0.0, maxDist, saturate(_Progress - 1.0));
                }

                // pixels outside the open radius are covered
                float covered = step(radius, dist);
                if (covered < 0.5) return fixed4(0, 0, 0, 0);

                // crisp glowing pixel ring along the iris border
                float isRim = step(dist, radius + 0.045) * step(0.015, radius) * step(radius, maxDist - 0.02);
                // subtle horizontal scanline tint inside covered area
                float scan = step(0.5, frac(floor(i.uv.y * _PixelRes.y) * 0.5)) * 0.035;
                fixed3 col = lerp(_FillColor.rgb + scan, _EdgeColor.rgb, isRim);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
