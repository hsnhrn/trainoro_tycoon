// Trainoro people (DR-026): the body atlas with its clothing recoloured at runtime, so each kit colour is just a
// material (no extra textures). _ClothMask R = main colour area, G = second colour area (two-tone designs, CHAR-005).
// Tint = the baked role atlases' rule (CharacterBuilder): keep the fabric's shading (value), take the colour's hue and
// saturation; done in sRGB so colours match the old atlases. Lighting: URP Blinn-Phong with wrapped light and a rim (GFX-001) (main + additional lights,
// clustered or not), no received shadows (KI-049), alpha clip for hair cards, two-sided.
// CHAR-006 / DR-035: squad kits print the Title sponsor on the chest. _PrintRect = that design's UV rect (u0, v0, u1, v1),
// _PrintRot = quarter turns CCW of the text in UV. Codex's B print area fills that rect exactly, so the shader uses the
// rect (on main-colour cloth only) and the game copy of the mask has no B: ASTC encodes RGB together, and B's hard edge
// left a visible outline in the R tint. The name comes from the
// global sponsor atlas (_SponsorLogoTex, slot _SponsorLogoUV = x, y, w, h; w = 0 → no print), set by SponsorVisibility.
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
        _PrintRect("Sponsor print rect (u0 v0 u1 v1)", Vector) = (0, 0, 0, 0)
        _PrintRot("Sponsor print quarter turns CCW", Float) = 0
        _PrintColor("Sponsor print colour", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _PatternMap("Kit pattern masks (ART-022, linear RGBA)", 2D) = "black" {}
        _PatternSelect("Kit pattern channel (one 1, rest 0; all 0 = plain)", Vector) = (0, 0, 0, 0)
        [NoScaleOffset] _BadgeTex("Club badge (EmblemArt, logo in the lower left quarter)", 2D) = "black" {}
        _BadgeRect("Club badge rect on design 1 (u0 v0 u1 v1; empty = none)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
        TEXTURE2D(_ClothMask); SAMPLER(sampler_ClothMask);
        TEXTURE2D(_SponsorLogoTex); SAMPLER(sampler_SponsorLogoTex);
        TEXTURE2D(_PatternMap); SAMPLER(sampler_PatternMap); // CHAR-010 / ART-022
        TEXTURE2D(_BadgeTex); SAMPLER(sampler_BadgeTex); // CLUB-LOGO
        float4 _SponsorLogoUV; // global

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ClothColor;
            half4 _ClothColor2;
            half _Cutoff;
            float4 _PrintRect;
            float _PrintRot;
            half4 _PrintColor;
            half4 _PatternSelect;
            float4 _BadgeRect;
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

            // Sponsor name alpha at this uv (0 outside the print rect or with no title sponsor). No divergent branch before
            // the sample: st is affine in uv, so its gradients stay correct right up to the rect edge (an early return
            // there left helper pixels with garbage derivatives → blurred mips as speckles along the edges).
            half SponsorPrint(float2 uv)
            {
                float2 size = max(_PrintRect.zw - _PrintRect.xy, 1e-5);
                float2 p = (uv - _PrintRect.xy) / size;
                int r = (int)round(_PrintRot) & 3;
                float2 st = r == 0 ? p : r == 1 ? float2(p.y, 1.0 - p.x) : r == 2 ? 1.0 - p : float2(1.0 - p.y, p.x);
                float2 a = _SponsorLogoUV.xy + saturate(st) * _SponsorLogoUV.zw;
                half v = SAMPLE_TEXTURE2D_GRAD(_SponsorLogoTex, sampler_SponsorLogoTex, a, ddx(st) * _SponsorLogoUV.zw, ddy(st) * _SponsorLogoUV.zw).r;
                // Outside the rect min(st, 1 - st) < 0 → 0; the outer 8 % fade out so the slot border never shows.
                float2 edge = saturate(min(st, 1.0 - st) * 12.5);
                return v * edge.x * edge.y;
            }

            // CLUB-LOGO: the club's badge over the heart. The three sport designs are quarters of one atlas with the same layout
            // (design 1 lower right, 2 upper left, 3 upper right), so one rect serves all; turned like the sponsor's name.
            half4 Badge(float2 uv)
            {
                float2 q = float2(uv.x < 0.5 ? uv.x + 0.5 : uv.x, uv.y >= 0.5 ? uv.y - 0.5 : uv.y);
                float2 size = max(_BadgeRect.zw - _BadgeRect.xy, 1e-5);
                float2 p = (q - _BadgeRect.xy) / size, dx = ddx(uv) / size, dy = ddy(uv) / size;
                int r = (int)round(_PrintRot) & 3;
                #define TURN(v, o) (r == 0 ? v : r == 1 ? float2(v.y, o - v.x) : r == 2 ? o - v : float2(o - v.y, v.x))
                float2 st = TURN(p, 1.0);
                half4 b = SAMPLE_TEXTURE2D_GRAD(_BadgeTex, sampler_BadgeTex, saturate(st) * 0.5, TURN(dx, 0.0) * 0.5, TURN(dy, 0.0) * 0.5);
                float2 inside = step(0.0, st) * step(st, 1.0);
                b.a *= inside.x * inside.y * (uv.x < 0.5 && uv.y < 0.5 ? 0.0 : 1.0);
                return b;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(c.a - _Cutoff);

                half2 m = SAMPLE_TEXTURE2D(_ClothMask, sampler_ClothMask, i.uv).rg;
                // Uniform condition (material + global), so the sample inside keeps valid derivatives.
                half ink = 0.0h;
                if (_PrintRect.z > _PrintRect.x && _SponsorLogoUV.z > 0.0) ink = SponsorPrint(i.uv);
                // CHAR-010: a kit pattern shows the second colour on the main cloth (uniform condition: plain kits skip the sample).
                half pattern = 0.0h;
                if (dot(_PatternSelect, 1.0h) > 0.5h) pattern = dot(SAMPLE_TEXTURE2D(_PatternMap, sampler_PatternMap, i.uv), _PatternSelect);
                if (m.r + m.g > 0.004h)
                {
                    half3 srgb = LinearToSRGB(c.rgb);
                    srgb = lerp(srgb, TintFabric(srgb, lerp(_ClothColor.rgb, _ClothColor2.rgb, pattern)), m.r);
                    srgb = lerp(srgb, TintFabric(srgb, _ClothColor2.rgb), m.g);
                    c.rgb = SRGBToLinear(srgb);
                }
                // Ink (main-colour cloth only) replaces the fabric colour; lighting below still shades the folds.
                c.rgb = lerp(c.rgb, _PrintColor.rgb * 0.85h, ink * step(0.5h, m.r));
                if (_BadgeRect.z > _BadgeRect.x) { half4 badge = Badge(i.uv); c.rgb = lerp(c.rgb, badge.rgb * 0.9h, badge.a * step(0.5h, m.r + m.g)); }

                half3 n = normalize(i.normalWS) * (IS_FRONT_VFACE(face, 1.0h, -1.0h));

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = float4(0, 0, 0, 0);
                inputData.fogCoord = i.fogAndVertexLight.x;
                inputData.vertexLighting = i.fogAndVertexLight.yzw;
                half3 around = SampleSH(n);
                inputData.bakedGI = around * 1.2h; // GFX-001: faces stay readable under the film-like colours
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = c.rgb;
                s.alpha = 1.0h;
                s.occlusion = 1.0h;
                s.normalTS = half3(0, 0, 1);

                half4 col = UniversalFragmentBlinnPhong(inputData, s);
                // GFX-001: light wraps softly round skin and cloth, and the room lights the outline against a dark background.
                Light sun = GetMainLight();
                half ndl = dot(n, sun.direction);
                half wrap = saturate((ndl + 0.45h) / 1.45h) - saturate(ndl);
                half rim = 1.0h - saturate(dot(n, inputData.viewDirectionWS));
                rim *= rim * rim;
                col.rgb += c.rgb * sun.color * (wrap * 0.45h) * half3(1.0h, 0.8h, 0.7h) + around * (rim * 0.28h) * (c.rgb * 0.6h + 0.15h);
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
