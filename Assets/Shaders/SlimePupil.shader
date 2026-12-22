// GDD 3.7 (V0.9.2, effet 5) : pupille des yeux du décor. Moins le joueur a de sérénité (_PupilDread, global, SerenityFx : 0 à 1),
// plus elle grandit, se déforme et ondule comme du slime (son contour se boursoufle et coule lentement). Sinon, une pupille noire
// lustrée ordinaire (maillage en sphère aplatie, XY : face de l'œil).
Shader "FunGame/SlimePupil"
{
    Properties
    {
        _Color ("Couleur", Color) = (0.01, 0.01, 0.01, 1)
        _Glossiness ("Lissé", Range(0, 1)) = 0.95
        _Grow ("Agrandissement maximal", Float) = 0.75
        _Ooze ("Déformation du contour", Float) = 0.35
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
        float _Grow, _Ooze;
        float _PupilDread;

        struct Input
        {
            float3 worldPos;
        };

        void vert(inout appdata_full v)
        {
            float dread = saturate(_PupilDread);
            if (dread <= 0.0) return;
            float2 xy = v.vertex.xy;
            float a = atan2(xy.y, xy.x);
            float t = _Time.y;
            // Contour boursouflé, qui coule lentement (trois ondulations de vitesses différentes) ; plus le centre de l'œil s'éloigne,
            // plus le bord est déformé.
            float wobble = sin(a * 3.0 + t * 1.3) * 0.5 + sin(a * 5.0 - t * 2.1 + 1.7) * 0.3 + sin(a * 2.0 + t * 0.7 + 4.1) * 0.4;
            float edge = saturate(length(xy) * 2.0);
            float grow = 1.0 + dread * (_Grow + _Ooze * wobble * edge);
            // Un peu plus étirée vers le bas : elle "coule".
            float sag = 1.0 + dread * 0.25 * saturate(-xy.y * 2.0) * (0.6 + 0.4 * sin(t * 0.9 + a));
            v.vertex.x *= grow;
            v.vertex.y *= grow * sag;
            // Surface légèrement bombée et agitée (reflets qui bougent).
            v.vertex.z *= 1.0 + dread * 0.6 * (0.5 + 0.5 * sin(t * 1.7 + a * 4.0));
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
