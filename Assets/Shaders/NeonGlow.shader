// Forte lumière au ras d'un néon : un rectangle posé sur le plafond (ou le mur) multiplie l'éclairage déjà présent, d'autant plus que
// le tube est proche. L'effet décroît en douceur et vaut exactement zéro à _Radius : au-delà, l'éclairage est inchangé.
// Aucune lampe en plus : le nombre de lampes calculées par surface ne change pas.
// uv : position sur la surface depuis le centre du néon (m) ; uv2 : demi-dimensions du tube (m) ; uv3.x : écart entre tube et surface (m).
Shader "FunGame/NeonGlow"
{
    Properties
    {
        _Color ("Teinte", Color) = (0.85, 0.87, 0.9, 1)
        _Boost ("Éclairage en plus contre le tube (x)", Float) = 18
        _Add ("Lumière propre contre le tube", Float) = 0.3
        _Radius ("Rayon (m)", Float) = 2
        _Breathes ("Respire avec les néons de l'Échiquier (0/1)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        Cull Off
        Offset -1, -1

        CGINCLUDE
        #include "UnityCG.cginc"
        fixed4 _Color;
        float _Boost, _Add, _Radius, _Breathes;
        // V0.9.2 : respiration des néons de l'Échiquier et du Tutoriel (FlickerLight.Breath : 0 au plus bas, 1 au plus haut). Contre le
        // tube, l'éclairage multiplié est déjà blanc : la lueur suit donc la respiration par sa taille (elle s'étend dans son rayon) et
        // par sa force. Au plus bas : la lueur d'avant.
        float _NeonBreath;

        struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; float2 uv3 : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 tube : TEXCOORD1; UNITY_FOG_COORDS(2) };

        v2f vert(appdata v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            v2f o;
            o.pos = UnityObjectToClipPos(v.vertex);
            o.uv = v.uv;
            o.tube = float3(v.uv2, v.uv3.x);
            UNITY_TRANSFER_FOG(o, o.pos);
            return o;
        }

        // 1 contre le tube, 0 (en pente douce) au rayon.
        float Near(v2f i)
        {
            float d = length(float3(max(abs(i.uv) - i.tube.xy, 0.0), i.tube.z));
            float s = saturate(1.0 - d / _Radius);
            float b = saturate(_NeonBreath) * _Breathes;
            return pow(s, 2.0 - 0.3 * b) * (1.0 + 0.25 * b);
        }
        ENDCG

        // Éclairage présent multiplié (il suit donc les grésillements, le Couvre Feu et la Lumière Rouge).
        Pass
        {
            Blend DstColor One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            half4 frag(v2f i) : SV_Target
            {
                half4 c = half4((_Boost * Near(i)).xxx, 1);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0, 0, 0, 0));
                return c;
            }
            ENDCG
        }
        // Un peu de lumière propre : un néon sans lampe (WorldBuilder.ThinLights) éclaire lui aussi ce qui le touche.
        Pass
        {
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            half4 frag(v2f i) : SV_Target
            {
                half4 c = half4(_Color.rgb * _Add * Near(i), 1);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0, 0, 0, 0));
                return c;
            }
            ENDCG
        }
    }
}
