// GFX-001: trees and hedges. The models are simple round shapes; this gives them leaves: a tiling leaf picture laid on by the
// world position turns the light and darkens the gaps, and frays the outline (holes where a face is seen from the side).
Shader "Trainoro/Foliage"
{
    Properties
    {
        [MainColor] _BaseColor("Leaves", Color) = (0.19, 0.37, 0.14, 1)
        [NoScaleOffset] _Leaves("Leaves (RG direction, B depth, linear)", 2D) = "gray" {}
        _Size("Metres per picture", Float) = 1.5
        _Fray("Frayed outline", Range(0, 1)) = 0.75
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_Leaves); SAMPLER(sampler_Leaves);
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Size;
            half _Fray;
        CBUFFER_END
        struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; half4 n : TEXCOORD1; };
            V Vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v);
                o.w = TransformObjectToWorld(v.p.xyz);
                o.p = TransformWorldToHClip(o.w);
                o.n = half4(TransformObjectToWorldNormal(v.n), ComputeFogFactor(o.p.z));
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half3 n = normalize(i.n.xyz), view = GetWorldSpaceNormalizeViewDir(i.w), a = abs(n);
                float2 uv = a.y > max(a.x, a.z) ? i.w.xz : a.x > a.z ? i.w.zy : i.w.xy;
                half3 t = SAMPLE_TEXTURE2D(_Leaves, sampler_Leaves, uv / _Size).rgb;
                half side = 1.0h - abs(dot(n, view));
                clip(t.b - side * side * _Fray * 0.85h);
                half2 d = t.rg * 2.0h - 1.0h;
                half3 right = normalize(cross(half3(0.02h, 1.0h, 0.03h), n));
                half3 l = normalize(n + right * d.x * 0.9h + half3(0.0h, d.y * 0.7h + 0.25h, 0.0h));
                Light sun = GetMainLight();
                half ndl = dot(l, sun.direction);
                half lit = saturate(ndl * 0.65h + 0.35h);
                half through = saturate(-dot(view, sun.direction)) * 0.35h; // light shining through the leaves
                half broad = sin(i.w.x * 0.9 + i.w.z * 0.7) * 0.06h + 1.0h; // no two trees quite the same green
                half3 c = _BaseColor.rgb * half3(1.12h * broad, 1.0h, 0.8h) * (0.35h + t.b * 1.05h);
                half3 col = c * (sun.color * (lit * lit + through) + SampleSH(l) * (0.5h + 0.5h * t.b));
                return half4(MixFog(col, i.n.w), 1.0h);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            float3 _LightDirection;
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float4 Vert(A v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(v.p.xyz), TransformObjectToWorldNormal(v.n), _LightDirection)));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            float4 Vert(A v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.p.xyz); }
            half4 Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
    FallBack Off
}
