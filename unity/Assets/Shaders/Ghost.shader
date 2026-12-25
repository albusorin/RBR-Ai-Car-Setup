// Translucent "ghost" look for the compare car: a faint fill with a brighter rim where surfaces
// turn away from the camera, so its outline reads clearly over the solid car.
// A plain unlit shader with no LightMode tag, which renders in both URP and the built-in pipeline.
Shader "RbrSetup/Ghost"
{
    Properties
    {
        _Color ("Fill", Color) = (0.30, 0.80, 1.00, 0.18)
        _RimColor ("Rim", Color) = (0.55, 0.92, 1.00, 0.85)
        _RimPower ("Rim power", Range(0.5, 8)) = 2.5
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            // Pull the ghost slightly towards the camera, so where it matches the solid car exactly
            // it draws on top instead of flickering.
            Offset -1, -1

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            fixed4 _RimColor;
            float _RimPower;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 viewDir : TEXCOORD1;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.viewDir = WorldSpaceViewDir(v.vertex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float facing = saturate(dot(normalize(i.normal), normalize(i.viewDir)));
                float rim = pow(1.0 - facing, _RimPower);
                return lerp(_Color, _RimColor, rim);
            }
            ENDCG
        }
    }

    FallBack Off
}
