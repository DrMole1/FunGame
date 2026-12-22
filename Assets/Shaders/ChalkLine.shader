// Trait de craie grise tracé à la main (comme les images de la cloche qui balance), le long des arêtes de l'Échiquier
// (WorldBuilder.Chalk). Chaque trait est un ruban tourné vers la caméra ; tout le dessin est fait ici : tracé qui tremble, largeur
// irrégulière, second trait gris de brouillon, grain. Plusieurs fois par seconde, il est redessiné autrement.
// Il se voit d'autant moins que l'endroit est sombre : lampes proches (ChalkLight), lumière ambiante et lampe du joueur.
Shader "FunGame/ChalkLine"
{
    Properties
    {
        _Color ("Craie", Color) = (0.5, 0.5, 0.5, 1)
        _HalfWidth ("Demi-largeur du ruban (m)", Float) = 0.08
        _Stroke ("Demi-épaisseur du trait (m)", Float) = 0.015
        _Wobble ("Tremblement (m)", Float) = 0.03
        _Fps ("Dessins par seconde", Float) = 7
        _FullLight ("Lumière où le trait se voit presque en entier", Float) = 0.15
        _Dark ("Visibilité dans le noir complet", Range(0, 1)) = 0.04
        _Pull ("Relief traversé (m) : pattes des Super Monticules", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _HalfWidth, _Stroke, _Wobble, _Fps, _FullLight, _Dark, _Pull;
            // Niveau actuel de chaque lampe (64 x 64 cases), lampe du joueur (position, éclat) et sa portée.
            sampler2D_float _ChalkLevels;
            float4 _ChalkPlayer;
            float _ChalkPlayerRange;
            // GDD 3.7 (V0.9.2, effet 2, SerenityFx) : avance de l'horloge des dessins (traits plus agités), manque de sérénité (0 à 1 :
            // brins en plus), et sous 50 de sérénité (0 à 1) : traits des carreaux du damier qui apparaissent.
            float _ChalkExtraTime, _ChalkDread, _ChalkReveal;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;      // direction du trait
                float4 uv : TEXCOORD0;       // x : distance le long du trait (m), y : côté (-1 ou 1), z : graine, w : longueur du trait
                float4 ids : TEXCOORD1;      // cases des quatre lampes les plus fortes
                float4 weights : TEXCOORD2;  // et leur force à cet endroit
                float4 extra : TEXCOORD3;    // x : seuil d'apparition (carreaux du damier, 0 à 1 ; 0 : toujours visible)
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;       // y : écart au milieu du ruban (m, à l'échelle du trait)
                float3 scale : TEXCOORD1;    // x : élargissement de loin, y : taille d'un pixel (m), z : visibilité selon la lumière
                UNITY_FOG_COORDS(2)
                float shown : TEXCOORD3;     // apparition (carreaux du damier)
            };

            float Hash(float2 p)
            {
                float3 p3 = frac(p.xyx * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // Bruit le long du trait, entre -1 et 1.
            float Noise1(float x, float seed)
            {
                float i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(Hash(float2(i, seed)), Hash(float2(i + 1.0, seed)), f) * 2.0 - 1.0;
            }

            float Level(float id)
            {
                return tex2Dlod(_ChalkLevels, float4((fmod(id, 64.0) + 0.5) / 64.0, (floor(id / 64.0) + 0.5) / 64.0, 0.0, 0.0)).r;
            }

            // Visibilité (0 à 1) selon la lumière reçue.
            float Visibility(float3 world, float4 ids, float4 weights)
            {
                float light = dot(weights, float4(Level(ids.x), Level(ids.y), Level(ids.z), Level(ids.w)));
                float t = distance(world, _ChalkPlayer.xyz) / max(_ChalkPlayerRange, 0.01);
                light += _ChalkPlayer.w * saturate((1.0 - t) * 5.0) / (1.0 + 25.0 * t * t);
                light += dot(UNITY_LIGHTMODEL_AMBIENT.rgb, float3(0.3, 0.59, 0.11));
                return lerp(_Dark, 1.0, 1.0 - exp(-light / _FullLight));
            }

            v2f vert(appdata v)
            {
                v2f o;
                // Trait d'un carreau pas encore apparu : rien à dessiner (sommets rassemblés hors de l'écran).
                // (Le bas du fondu ne descend jamais sous 0 : sans manque de sérénité, aucun carreau ne reste visible.)
                float shown = v.extra.x > 0.0 ? smoothstep(max(v.extra.x - 0.12, 0.0), v.extra.x, _ChalkReveal) : 1.0;
                o.shown = shown;
                if (shown <= 0.0)
                {
                    o.pos = float4(0.0, 0.0, -2.0, 1.0);
                    o.uv = 0;
                    o.scale = 0;
                    UNITY_TRANSFER_FOG(o, o.pos);
                    return o;
                }
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float visible = Visibility(world, v.ids, v.weights);
                float3 dir = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                float3 view = _WorldSpaceCameraPos - world;
                float dist = max(length(view), 0.001);
                float3 side = cross(dir, view);
                side /= max(length(side), 0.0001);
                // De loin, le ruban garde au moins quelques pixels de large : le trait ne scintille pas.
                float pixel = 2.0 * dist / max(abs(UNITY_MATRIX_P[1][1]) * _ScreenParams.y, 1.0);
                float k = max(1.0, pixel * 0.7 / _Stroke);
                float halfWidth = _HalfWidth * k;
                world += side * v.uv.y * halfWidth;
                // Rapproché de la caméra le long du regard (même place à l'écran) : les parois ne rognent pas le bord du ruban.
                world += view / dist * min(halfWidth, dist * 0.3);
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                // Même place à l'écran, mais comparé au décor comme s'il était plus proche : les petites bosses ne le coupent pas.
                float4 ahead = mul(UNITY_MATRIX_VP, float4(world + view / dist * min(_Pull, dist * 0.3), 1.0));
                if (_Pull > 0.0) o.pos.z = ahead.z / ahead.w * o.pos.w;
                o.uv = float4(v.uv.x, v.uv.y * _HalfWidth, v.uv.z, v.uv.w);
                o.scale = float3(k, pixel, visible);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            // Un trait : présence (0 à 1) au point (le long, écart).
            float Stroke(float along, float across, float len, float still, float seed, float width, float aa, float detail)
            {
                float center = _Wobble * (0.45 * Noise1(along * 0.7, still) + 0.55 * Noise1(along * 1.3, seed))
                    + _Wobble * 0.3 * Noise1(along * 5.0, seed + 3.0);
                float w = width * (1.0 + 0.35 * Noise1(along * 2.6, seed + 7.0));
                // Bord rugueux, différent de chaque côté.
                float edge = across > center ? 11.0 : 17.0;
                w += width * detail * (0.14 * Noise1(along * 38.0, seed + edge) + 0.16 * Noise1(along * 130.0, seed + edge + 5.0));
                float a = 1.0 - smoothstep(w - aa, w + aa, abs(across - center));
                // Le trait commence et finit un peu avant ou après l'angle.
                float from = -0.07 + 0.09 * Hash(float2(seed, 1.7)), to = len + 0.07 - 0.09 * Hash(float2(seed, 5.3));
                return a * smoothstep(from - 0.01, from + 0.01, along) * (1.0 - smoothstep(to - 0.01, to + 0.01, along));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float along = i.uv.x, across = i.uv.y, still = i.uv.z, len = i.uv.w;
                float k = i.scale.x;
                // Numéro du dessin : chaque trait change à son propre instant.
                float drawing = fmod(floor((_Time.y + _ChalkExtraTime) * _Fps + Hash(float2(still, 2.1))), 61.0);
                float seed = still + drawing * 3.137;
                float aa = max(i.scale.y / k * 0.75, 0.0012);
                float detail = saturate(1.5 - i.scale.y * 150.0);   // le grain disparaît de loin

                float main = Stroke(along, across, len, still, seed, _Stroke, aa, detail);
                // Second trait, gris, qui ne suit le premier que par endroits.
                float ghost = Stroke(along, across, len, still + 23.0, seed + 41.0, _Stroke * 0.7, aa, detail);
                ghost *= 0.6 * smoothstep(-0.25, 0.35, Noise1(along * 0.9, seed + 29.0));
                // Manque de sérénité : deux brins de plus, l'un après l'autre.
                float more = 0.0;
                if (_ChalkDread > 0.001)
                {
                    float third = Stroke(along, across, len, still + 47.0, seed + 67.0, _Stroke * 0.85, aa, detail);
                    float fourth = Stroke(along, across, len, still + 71.0, seed + 89.0, _Stroke * 0.75, aa, detail);
                    more = max(third * saturate(_ChalkDread * 2.0), fourth * saturate(_ChalkDread * 2.0 - 1.0));
                }

                // Grain de la craie : petits manques.
                // (stries allongées dans le sens du trait)
                float row = across * 480.0;
                float streak = lerp(Noise1(along * 22.0, seed + floor(row) * 1.7), Noise1(along * 22.0, seed + floor(row) * 1.7 + 1.7), frac(row));
                float gaps = 1.0 - detail * 0.6 * smoothstep(0.25, 0.75, streak) - detail * 0.3 * saturate(Noise1(along * 9.0, seed + 31.0) - 0.35);
                main *= gaps;
                ghost *= gaps;
                more *= gaps;
                ghost = max(ghost, more * 0.85);

                float alpha = (main + ghost * (1.0 - main)) * i.shown;
                clip(alpha - 0.004);
                float3 col = _Color.rgb * lerp(0.6, 1.0, main / max(alpha, 0.001)) * lerp(0.4, 1.0, i.scale.z);
                // De loin, le trait est élargi : il s'estompe d'autant.
                fixed4 result = fixed4(col, alpha * _Color.a * i.scale.z / sqrt(k));
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
}
