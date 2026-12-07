// T-S2-05 : sol de la carte tactique. Mélange de 9 textures de sol (Texture2DArray) selon 9 poids par sommet
// (TEXCOORD0 à 2, calculés par TerrainMesher), éclairage simple : ambiante + Lambert vers _GsrSunDir (global).
Shader "GSR/Ground"
{
    Properties
    {
        _Grounds ("Sols", 2DArray) = "" {}
        _TileM ("Tuile (m)", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off // les jupes de bord de bloc sont vues des deux côtés
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma require 2darray
            #include "UnityCG.cginc"

            UNITY_DECLARE_TEX2DARRAY(_Grounds);
            float _TileM;
            float4 _GsrSunDir;
            float _GsrAmbient;
            sampler2D _GsrOverlay;     // T-S2-07 : calque de debug (DebugOverlayView), une texel par cellule
            float4 _GsrOverlaySize;    // largeur et hauteur de la carte, en cellules
            float _GsrOverlayOn;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 w0 : TEXCOORD0;
                float4 w1 : TEXCOORD1;
                float4 w2 : TEXCOORD2;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 w0 : TEXCOORD2;
                float4 w1 : TEXCOORD3;
                float w8 : TEXCOORD4;
                float2 map : TEXCOORD5;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                float2 world = mul(unity_ObjectToWorld, v.vertex).xz;
                o.uv = world / _TileM;
                o.map = world / max(_GsrOverlaySize.xy, 1);
                o.w0 = v.w0;
                o.w1 = v.w1;
                o.w8 = v.w2.x;
                return o;
            }

            float3 Ground(float2 uv, float slice)
            {
                return UNITY_SAMPLE_TEX2DARRAY(_Grounds, float3(uv, slice)).rgb;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 c = i.w0.x * Ground(i.uv, 0) + i.w0.y * Ground(i.uv, 1) + i.w0.z * Ground(i.uv, 2)
                    + i.w0.w * Ground(i.uv, 3) + i.w1.x * Ground(i.uv, 4) + i.w1.y * Ground(i.uv, 5)
                    + i.w1.z * Ground(i.uv, 6) + i.w1.w * Ground(i.uv, 7) + i.w8 * Ground(i.uv, 8);
                if (_GsrOverlayOn > 0.5)
                {
                    c = tex2D(_GsrOverlay, i.map).rgb;
                }
                float sun = saturate(dot(normalize(i.normal), _GsrSunDir.xyz));
                return fixed4(c * (_GsrAmbient + (1 - _GsrAmbient) * sun), 1);
            }
            ENDCG
        }
    }
}
