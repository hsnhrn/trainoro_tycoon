// GFX-001: daytime sky with soft clouds and a hazy horizon that has the fog's colour, so the ground fades into it.
Shader "Trainoro/Sky"
{
    Properties
    {
        _Zenith("Zenith", Color) = (0.16, 0.36, 0.68, 1)
        _Middle("Middle", Color) = (0.42, 0.63, 0.86, 1)
        _Horizon("Horizon (= fog colour)", Color) = (0.75, 0.83, 0.9, 1)
        _Cloud("Clouds", Color) = (1, 0.99, 0.97, 1)
        _Cover("Cloud cover", Range(0, 1)) = 0.45
        _Drift("Cloud drift", Float) = 0.004
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Middle, _Horizon, _Cloud;
                half _Cover;
                float _Drift;
            CBUFFER_END
            struct A { float4 p : POSITION; };
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; };
            V Vert(A v) { V o; o.p = TransformObjectToHClip(v.p.xyz); o.d = v.p.xyz; return o; }
            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.d);
                half h = saturate(d.y);
                half3 c = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(0.0h, 0.22h, h));
                c = lerp(c, _Zenith.rgb, smoothstep(0.15h, 0.9h, h));
                if (d.y > 0.02)
                {
                    float2 p = d.xz / (d.y + 0.18) * 1.5 + _Time.y * _Drift;
                    half n = Noise(p) * 0.55 + Noise(p * 2.3 + 7.1) * 0.28 + Noise(p * 5.1 + 3.7) * 0.17;
                    half a = smoothstep(1.0h - _Cover, 1.0h - _Cover + 0.28h, n) * smoothstep(0.02h, 0.2h, h);
                    c = lerp(c, _Cloud.rgb * lerp(0.86h, 1.0h, n), a * 0.85h);
                }
                half3 sun = _MainLightColor.rgb * 0.25h;
                c += sun * pow(saturate(dot(d, _MainLightPosition.xyz)), 24.0h);
                return half4(c, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
