Shader "WallDance/ProceduralRibbon"
{
    Properties
    {
        _MainTex ("Ribbon PNG", 2D) = "white" {}
        _DynamicOpacity ("Dynamic opacity", Range(0,1)) = 1
        _StaticOpacity ("Static opacity", Range(0,1)) = 0.8
        _HeadX ("Head X", Float) = 0
        _MaxTrailLength ("Max trail length", Float) = 4.8
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Fragment { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float solid : TEXCOORD1; float worldX : TEXCOORD2; };
            sampler2D _MainTex;
            float _DynamicOpacity;
            float _StaticOpacity;
            float _HeadX;
            float _MaxTrailLength;
            Fragment vert(Vertex input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.solid = input.color.a;
                output.worldX = mul(unity_ObjectToWorld, input.position).x;
                return output;
            }
            fixed4 frag(Fragment input) : SV_Target
            {
                fixed4 color = tex2D(_MainTex, input.uv);
                float behind = max(0.0, _HeadX - input.worldX);
                float trailFade = _MaxTrailLength > 0.0 ? smoothstep(_MaxTrailLength, _MaxTrailLength * 0.55, behind) : 1.0;
                color.a *= lerp(_DynamicOpacity, _StaticOpacity, input.solid) * trailFade;
                return color;
            }
            ENDCG
        }
    }
}
