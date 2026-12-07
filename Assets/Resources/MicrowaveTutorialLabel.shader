Shader "LEFTOVERS/Microwave Tutorial Label"
{
    Properties
    {
        _Color ("Paper Tint", Color) = (1, 1, 1, 1)
        _MainTex ("Printed Label", 2D) = "white" {}
        _LetterMask ("Letter Masks (R: Glow, G: Ink)", 2D) = "black" {}
        _Glossiness ("Smoothness", Range(0, 1)) = 0
        _Metallic ("Metallic", Range(0, 1)) = 0
        _EmissionColor ("Glow Color", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows

        sampler2D _MainTex;
        sampler2D _LetterMask;
        fixed4 _Color;
        half _Glossiness;
        half _Metallic;
        half4 _EmissionColor;

        struct Input
        {
            float2 uv_MainTex;
        };

        void surf(Input input, inout SurfaceOutputStandard output)
        {
            fixed4 paper = tex2D(_MainTex, input.uv_MainTex) * _Color;
            half2 letterMask = tex2D(_LetterMask, input.uv_MainTex).rg;
            half ink = smoothstep(0.30h, 0.65h, letterMask.g);
            output.Albedo = paper.rgb;
            output.Emission = _EmissionColor.rgb * letterMask.r * (1.0h - ink);
            output.Smoothness = _Glossiness;
            output.Metallic = _Metallic;
            output.Alpha = paper.a;
        }
        ENDCG
    }

    Fallback "Standard"
}
