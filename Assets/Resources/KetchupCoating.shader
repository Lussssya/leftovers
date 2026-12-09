Shader "Leftovers/Ketchup Coating"
{
    Properties
    {
        _Color ("Ketchup color", Color) = (0.80,0.11,0.075,1)
        _MainTex ("Coverage", 2D) = "black" {}
        _Footprint ("Local XZ bounds", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Offset -1, -1
        CGPROGRAM
        #pragma surface surf Standard vertex:vert noshadow
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color;
        float4 _Footprint;
        struct Input { float2 footprintUV; float facingUp; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.footprintUV = (v.vertex.xz - _Footprint.xy) * _Footprint.zw;
            o.facingUp = v.normal.y;
        }
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            clip(i.facingUp - 0.01);
            clip(tex2D(_MainTex, i.footprintUV).a - 0.5);
            o.Albedo = _Color.rgb;
            o.Smoothness = 0.55;
        }
        ENDCG
    }
}
