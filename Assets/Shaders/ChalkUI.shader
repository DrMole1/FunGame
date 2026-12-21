// Trait de craie blanche autour d'un bouton de menu survolé (ChalkOutline) : le même tracé à la main que les traits gris de
// l'Échiquier (FunGame/ChalkLine : tremblement, largeur irrégulière, second trait, grain), redessiné plusieurs fois par seconde.
Shader "FunGame/ChalkUI"
{
    Properties
    {
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
        _Stroke ("Demi-épaisseur du trait (unités d'interface)", Float) = 1.5
        _Wobble ("Tremblement (unités d'interface)", Float) = 2.4
        _Fps ("Dessins par seconde", Float) = 7
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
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

            float _Stroke, _Wobble, _Fps;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;   // x : distance le long du trait (à l'échelle des traits de l'Échiquier), y : écart au milieu, z : graine
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float3 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv.xyz;
                return o;
            }

            float Hash(float2 p)
            {
                float3 p3 = frac(p.xyx * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise1(float x, float seed)
            {
                float i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(Hash(float2(i, seed)), Hash(float2(i + 1.0, seed)), f) * 2.0 - 1.0;
            }

            float Stroke(float along, float across, float still, float seed, float width, float aa)
            {
                float center = _Wobble * (0.45 * Noise1(along * 0.7, still) + 0.55 * Noise1(along * 1.3, seed))
                    + _Wobble * 0.3 * Noise1(along * 5.0, seed + 3.0);
                float w = width * (1.0 + 0.35 * Noise1(along * 2.6, seed + 7.0));
                float edge = across > center ? 11.0 : 17.0;
                w += width * 0.2 * Noise1(along * 38.0, seed + edge);
                return 1.0 - smoothstep(w - aa, w + aa, abs(across - center));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float along = i.uv.x, across = i.uv.y, still = i.uv.z;
                float drawing = fmod(floor(_Time.y * _Fps + Hash(float2(still, 2.1))), 61.0);
                float seed = still + drawing * 3.137;
                float aa = max(fwidth(across) * 0.75, 0.05);

                float main = Stroke(along, across, still, seed, _Stroke, aa);
                // Second trait, qui ne suit le premier que par endroits.
                float ghost = Stroke(along, across, still + 23.0, seed + 41.0, _Stroke * 0.7, aa);
                ghost *= 0.75 * smoothstep(-0.25, 0.35, Noise1(along * 0.9, seed + 29.0));

                // Grain de la craie : petits manques, en stries le long du trait.
                float row = across * 1.6;
                float streak = lerp(Noise1(along * 22.0, seed + floor(row) * 1.7), Noise1(along * 22.0, seed + floor(row) * 1.7 + 1.7), frac(row));
                float gaps = 1.0 - 0.55 * smoothstep(0.25, 0.75, streak);

                float alpha = (main + ghost * (1.0 - main)) * gaps;
                return fixed4(i.color.rgb, i.color.a * alpha);
            }
            ENDCG
        }
    }
}
