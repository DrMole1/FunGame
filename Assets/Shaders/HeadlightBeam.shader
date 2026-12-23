// Faisceau des phares du Roi : cône additif, vif près de la lentille, qui s'efface vers le bout et sur les bords.
// UV.y : 0 à la lentille, 1 au bout. Ni éclairage, ni ombre : la vraie lumière vient d'une seule lampe (Roi.cs).
Shader "FunGame/HeadlightBeam"
{
    Properties
    {
        _Color ("Couleur", Color) = (0.85, 0.93, 1, 1)
        _Intensity ("Intensité", Float) = 0.22
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Intensity;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.worldPos);
                float facing = abs(dot(normalize(i.normal), view));
                float fade = 1.0 - saturate(i.uv.y);
                return fixed4(_Color.rgb * _Intensity * fade * fade * facing * facing, 1);
            }
            ENDCG
        }
    }
}
