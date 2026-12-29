// GFX-001: soft dark patch where something stands on the floor (feet, table legs, separators). All patches of a hall are one
// mesh: uv = -1..1 across the patch, colour.a = strength. Multiplies what is under it; no texture, no lighting.
Shader "Trainoro/ContactShadow"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-400" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero, Zero One
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; half2 uv : TEXCOORD0; half a : TEXCOORD1; };
            V Vert(A v) { V o; o.p = TransformObjectToHClip(v.p.xyz); o.uv = v.uv; o.a = v.c.a; return o; }
            half4 Frag(V i) : SV_Target
            {
                half2 e = saturate(1.0h - i.uv * i.uv);
                half f = e.x * e.y;
                return half4((1.0h - i.a * f * (2.0h - f)).xxx, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
