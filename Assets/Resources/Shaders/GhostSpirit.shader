Shader "Ghost Scanner/Spirit"
{
    Properties
    {
        _Color ("Spirit Color", Color) = (0.53, 0.96, 1.0, 1.0)
        _EmissionColor ("Glow", Color) = (0.03, 0.05, 0.06, 1.0)
    }

    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Cull Off
        ZWrite On
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float3 worldPosition : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
            };

            fixed4 _Color;
            fixed4 _EmissionColor;

            v2f vert(appdata input)
            {
                v2f output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.worldPosition = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.worldNormal = UnityObjectToWorldNormal(input.normal);
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float3 viewDirection = normalize(_WorldSpaceCameraPos.xyz - input.worldPosition);
                float3 normal = normalize(input.worldNormal);
                float facing = abs(dot(normal, viewDirection));
                float light = saturate(dot(normal, normalize(float3(-0.45, 0.75, 0.48))));
                float silhouette = smoothstep(0.06, 0.42, facing);
                fixed3 color = _Color.rgb * (0.32 + silhouette * (0.34 + 0.34 * light)) + _EmissionColor.rgb;
                return fixed4(color, 1);
            }
            ENDCG
        }
    }

    Fallback "Unlit/Color"
}
