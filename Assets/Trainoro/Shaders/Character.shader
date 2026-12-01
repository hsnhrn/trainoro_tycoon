// Trainoro people (DR-026): the body atlas with its clothing recoloured at runtime, so each kit colour is just a
// material (no extra textures). _ClothMask R = main colour area, G = second colour area (two-tone designs, CHAR-005).
// Tint = the baked role atlases' rule (CharacterBuilder): keep the fabric's shading (value), take the colour's hue and
// saturation; done in sRGB so colours match the old atlases. Lighting: URP Blinn-Phong (main + additional lights,
// clustered or not), no received shadows (KI-049), alpha clip for hair cards, two-sided.
Shader "Trainoro/Character"
{
    Properties
    {
        [MainTexture] _BaseMap("Atlas", 2D) = "white" {}
        [MainColor] _BaseColor("Base colour", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _ClothMask("Cloth mask (R main, G second)", 2D) = "black" {}
        _ClothColor("Cloth colour", Color) = (0.95, 0.45, 0.1, 1)
        _ClothColor2("Second cloth colour", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha cutoff", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
        TEXTURE2D(_ClothMask); SAMPLER(sampler_ClothMask);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ClothColor;
            half4 _ClothColor2;
            half _Cutoff;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 fogAndVertexLight : TEXCOORD3; // x fog, yzw vertex lights
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogAndVertexLight = half4(ComputeFogFactor(p.positionCS.z), VertexLighting(p.positionWS, n.normalWS));
                return o;
            }

            // Hue / saturation from the colour, shading from the fabric (sRGB, as the old baked atlases).
            half3 TintFabric(half3 fabricSrgb, half3 colourLinear)
            {
                half3 f = RgbToHsv(fabricSrgb);
                half3 t = RgbToHsv(LinearToSRGB(colourLinear));
                return HsvToRgb(half3(t.x, lerp(f.y, t.y, 0.85h), saturate(f.z * (0.55h + t.z * 0.6h))));
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(c.a - _Cutoff);

                half2 m = SAMPLE_TEXTURE2D(_ClothMask, sampler_ClothMask, i.uv).rg;
                if (m.r + m.g > 0.004h)
                {
                    half3 srgb = LinearToSRGB(c.rgb);
                    srgb = lerp(srgb, TintFabric(srgb, _ClothColor.rgb), m.r);
                    srgb = lerp(srgb, TintFabric(srgb, _ClothColor2.rgb), m.g);
                    c.rgb = SRGBToLinear(srgb);
                }

                half3 n = normalize(i.normalWS) * (IS_FRONT_VFACE(face, 1.0h, -1.0h));

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = float4(0, 0, 0, 0);
                inputData.fogCoord = i.fogAndVertexLight.x;
                inputData.vertexLighting = i.fogAndVertexLight.yzw;
                inputData.bakedGI = SampleSH(n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = c.rgb;
                s.alpha = 1.0h;
                s.occlusion = 1.0h;
                s.normalTS = half3(0, 0, 1);

                half4 col = UniversalFragmentBlinnPhong(inputData, s);
                col.rgb = MixFog(col.rgb, inputData.fogCoord);
                col.a = 1.0h;
                return col;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V DepthVert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half DepthFrag(V i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
