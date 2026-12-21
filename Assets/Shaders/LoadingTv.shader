// Coupures de télévision de l'écran de chargement (LoadingTv) : signal brouillé dans les bandes décrochées, qui s'ajoute à l'image.
// Rien en dehors des bandes.
Shader "FunGame/LoadingTv"
{
    Properties
    {
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
        _Strength ("Force (0 à 1, animée par LoadingTv)", Range(0, 1)) = 0
        _Clock ("Temps réel (animé par LoadingTv)", Float) = 0
        _Rows ("Nombre de lignes de l'écran", Float) = 240
        _Cuts ("Coupures", Range(0, 1)) = 0.03
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend One One
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Strength, _Clock, _Rows, _Cuts;
            // Bandes coupées : bas, haut (part de la hauteur), graine, 1 si visible.
            float4 _Cut0, _Cut1;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            float Hash(float2 p)
            {
                float3 p3 = frac(p.xyx * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Cut(float4 cut, float2 uv, float col, float row, float tick)
            {
                float inside = cut.w * step(cut.x, uv.y) * step(uv.y, cut.y);
                // Signal brouillé en longs segments, plus clair sur la ligne du haut et celle du bas de la bande.
                float dash = Hash(float2(floor(col / 22.0 + cut.z), floor(row / 2.0) + tick));
                float edge = step(min(uv.y - cut.x, cut.y - uv.y) * _Rows, 1.0);
                return inside * _Cuts * (0.15 + 0.85 * dash * dash * dash + edge * 1.5 * step(0.35, dash));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 18 images par seconde : le brouillage change sans papillonner.
                float tick = fmod(floor(_Clock * 18.0), 509.0);
                float row = floor(i.uv.y * _Rows);
                // Pixels plus larges que hauts, comme sur un tube.
                float col = floor(i.uv.x * _Rows * _ScreenParams.x / _ScreenParams.y / 1.6);
                float light = Cut(_Cut0, i.uv, col, row, tick) + Cut(_Cut1, i.uv, col, row, tick);
                return fixed4(light * float3(0.86, 0.95, 1.0) * _Strength, 0.0);
            }
            ENDCG
        }
    }
}
