// Câbles ronds des glyphes (WorldBuilder.Cable), sans éclairage : plus clairs au milieu que sur les bords, vus de n'importe où, pour que
// leur volume se voie, éteints (noirs) comme allumés (blancs). Allumé du glyphe jusqu'à '_Head' mètres (impulsion : CablePulse).
Shader "FunGame/Cable"
{
    Properties
    {
        _Color ("Milieu", Color) = (0.1, 0.1, 0.11, 1)
        _Edge ("Bord", Color) = (0.01, 0.01, 0.012, 1)
        _Power ("Finesse du reflet", Float) = 2
        _LitColor ("Milieu, allumé", Color) = (1, 1, 1, 1)
        _LitEdge ("Bord, allumé", Color) = (0.55, 0.57, 0.62, 1)
        _Head ("Longueur allumée", Float) = -10
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color, _Edge, _LitColor, _LitEdge;
            float _Power, _Head;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                float along : TEXCOORD2;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = _WorldSpaceCameraPos - mul(unity_ObjectToWorld, v.vertex).xyz;
                o.along = v.texcoord.x;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                // Reflet un peu au-dessus du milieu : lumière venue d'en haut.
                float facing = saturate(dot(n, normalize(normalize(i.view) + float3(0, 0.35, 0))));
                float lit = saturate((_Head - i.along) * 8.0 + 0.5);
                float3 dark = lerp(_Edge.rgb, _Color.rgb, pow(facing, _Power));
                return fixed4(lerp(dark, lerp(_LitEdge.rgb, _LitColor.rgb, facing), lit), 1);
            }
            ENDCG
        }
    }
}
