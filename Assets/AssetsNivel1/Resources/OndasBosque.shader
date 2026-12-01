Shader "Jardin/OndasBosque"
{
    Properties
    {
        _Color ("Color", Color) = (.19, .55, .63, 1)
        _Ondas ("Intensidad de ondas", Range(0,1)) = .18
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+4" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            struct Datos { float4 vertex : POSITION; };
            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float2 mundo : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };
            float4 _Color;
            float _Ondas;

            Varyings Vert(Datos v)
            {
                Varyings salida;
                salida.vertex = UnityObjectToClipPos(v.vertex);
                salida.mundo = mul(unity_ObjectToWorld, v.vertex).xz;
                UNITY_TRANSFER_FOG(salida, salida.vertex);
                return salida;
            }

            fixed4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.mundo;
                float ondas = sin(dot(p, float2(4.1, 6.9)) + _Time.y * 1.45 +
                    .7 * sin(p.x * 2.6 - _Time.y * .8));
                float cresta = smoothstep(.83, 1, ondas) *
                    (.5 + .5 * sin(dot(p, float2(8.2, -2.9)) - _Time.y));
                fixed4 color = _Color;
                color.rgb *= 1 + _Ondas * (.36 * ondas + .66 * cresta);
                UNITY_APPLY_FOG(i.fogCoord, color);
                return color;
            }
            ENDHLSL
        }
    }
}
