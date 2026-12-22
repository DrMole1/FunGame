// GDD 3.7 (V0.9.2, effet 4) : miasme noir autour d'un œil du décor, sous 50 de sérénité (_Miasma, global, SerenityFx : 0 à 1).
// Des bulles de liquide noir visqueux collées à la surface (mur, plafond ou sol) : chaque bulle a son seuil (plus loin de l'œil,
// plus tard elle apparaît), grossit à partir de son centre et palpite lentement. Moins le joueur a de sérénité, plus la surface
// couverte est grande. Sommets : position ; uv2 (xyz : centre de la bulle, w : seuil d'apparition, 0 à 1).
Shader "FunGame/Miasma"
{
    Properties
    {
        _Color ("Couleur", Color) = (0.008, 0.008, 0.01, 1)
        _Glossiness ("Lissé", Range(0, 1)) = 0.92
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard vertex:vert
        #pragma target 3.0
        #pragma multi_compile_instancing

        fixed4 _Color;
        half _Glossiness;
        float _Miasma;

        struct Input
        {
            float3 worldPos;
        };

        void vert(inout appdata_full v)
        {
            float3 center = v.texcoord1.xyz;
            float threshold = v.texcoord1.w;
            float grown = smoothstep(threshold, threshold + 0.18, saturate(_Miasma));
            // Palpitation lente, différente pour chaque bulle.
            float t = _Time.y;
            float pulse = 1.0 + 0.12 * sin(t * 1.9 + center.x * 9.0 + center.y * 7.0) * grown;
            v.vertex.xyz = center + (v.vertex.xyz - center) * grown * pulse;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            o.Albedo = _Color.rgb;
            o.Smoothness = _Glossiness;
            o.Metallic = 0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
