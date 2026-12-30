// The finished opening picture on the screen. Its values are display values; the game works in linear light, so they are
// turned once here. The vertex colour's alpha lets the game through at the end.
Shader "LogistiCore/Opening Show"
{
    Properties
    {
        [PerRendererData] _MainTex("Picture", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(appdata_full input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                output.uv = input.texcoord.xy;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 color = tex2D(_MainTex, input.uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                color = float3(GammaToLinearSpaceExact(color.r), GammaToLinearSpaceExact(color.g), GammaToLinearSpaceExact(color.b));
                #endif
                return float4(color, input.color.a);
            }
            ENDHLSL
        }
    }
}
