// T-S2-05 : couleur franche (_Color × couleur de sommet) et éclairage simple, instanciable sur GPU : silhouettes des
// décors (DrawMeshInstanced) et plan d'eau (couleurs de sommet).
Shader "GSR/Flat"
{
    Properties
    {
        _Color ("Couleur", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _Color;
            float4 _GsrSunDir;
            float _GsrAmbient;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float sun = saturate(dot(normalize(i.normal), _GsrSunDir.xyz));
                return fixed4(i.color.rgb * (_GsrAmbient + (1 - _GsrAmbient) * sun), 1);
            }
            ENDCG
        }
    }
}
