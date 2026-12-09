// Ascension ocean: deep water colour, sky reflection with Fresnel, light glowing through the wave crests,
// sun glint, two layers of moving ripples, and foam on the crests (foam and height come from the mesh colours
// that WaterSurface writes each frame). Lightning brightens the sea through _Flash.
Shader "Ascension/Ocean"
{
    Properties
    {
        _DeepColor ("Deep water", Color) = (0.006, 0.035, 0.06, 1)
        _ShallowColor ("Body (crests)", Color) = (0.03, 0.15, 0.19, 1)
        _SSSColor ("Light through crests", Color) = (0.08, 0.42, 0.40, 1)
        _FoamColor ("Foam", Color) = (0.92, 0.96, 0.98, 1)
        _SkyColor ("Sky colour (storm)", Color) = (0.18, 0.22, 0.27, 1)
        [Normal] _BumpMap ("Ripples", 2D) = "bump" {}
        _FoamTex ("Foam pattern", 2D) = "white" {}
        _BumpScale ("Ripple strength", Float) = 0.7
        _Tiling1 ("Ripple tiling A", Float) = 0.07
        _Tiling2 ("Ripple tiling B", Float) = 0.19
        _Scroll ("Ripple scroll", Vector) = (0.025, 0.012, -0.016, 0.02)
        _Storm ("Storm", Range(0, 1)) = 0
        _Flash ("Lightning", Float) = 0
        _ReflStrength ("Use sky probe", Range(0, 1)) = 1
        _Gloss ("Sun glint sharpness", Float) = 700
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
        half4 _DeepColor, _ShallowColor, _SSSColor, _FoamColor, _SkyColor;
        float4 _BumpMap_ST, _FoamTex_ST, _Scroll;
        float _BumpScale, _Tiling1, _Tiling2, _Storm, _Flash, _ReflStrength, _Gloss;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_FoamTex); SAMPLER(sampler_FoamTex);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 foamHeight : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.foamHeight = float2(i.color.r, i.color.g * 2.0 - 1.0);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float3 Ripple(float2 uv) { return UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale); }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y; float2 xz = i.positionWS.xz;
                float3 r1 = Ripple(xz * _Tiling1 + _Scroll.xy * t);
                float3 r2 = Ripple(xz * _Tiling2 + _Scroll.zw * t);
                float dist = length(i.positionWS - GetCameraPositionWS());
                float fade = saturate(1.0 - dist / 140.0);              // ripples calm down with distance (no shimmer)
                float2 rip = (r1.xy + r2.xy) * fade;
                float3 N = normalize(normalize(i.normalWS) + float3(rip.x, 0, rip.y));
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light L = GetMainLight();

                float NdotV = saturate(dot(N, V));
                float F = 0.02 + 0.5 * pow(1.0 - NdotV, 5.0);   // keep the deep colour; a full mirror made the far sea look like pale sand
                float3 R = reflect(-V, N); R.y = abs(R.y);
                half3 env = GlossyEnvironmentReflection(R, 0.08h, 1.0h);
                half3 refl = lerp(_SkyColor.rgb, env, _ReflStrength);

                float h = i.foamHeight.y;
                half3 ambient = SampleSH(N);
                half3 body = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(h * 0.5 + 0.45));
                body *= ambient * 1.3 + L.color * saturate(dot(N, L.direction)) * 0.35;
                // sunlight shining through the thin tops of waves
                float sss = pow(saturate(dot(V, -L.direction)), 4.0) * saturate(h * 0.7 + 0.1) + saturate(h) * 0.18;
                body += _SSSColor.rgb * sss * (L.color * 0.55 + ambient * 0.5);

                half3 c = lerp(body, refl, F);
                float3 Hv = normalize(L.direction + V);
                c += L.color * pow(saturate(dot(N, Hv)), _Gloss) * 5.0 * (1.0 - _Storm * 0.75);

                // foam: on the crests, broken up by a moving pattern
                float pat = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, xz * 0.09 + _Scroll.xy * t * 0.6).a;
                float pat2 = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, xz * 0.031 - _Scroll.zw * t * 0.4).a;
                float f = i.foamHeight.x;
                float foam = saturate(smoothstep(0.35, 0.75, pat * 0.6 + pat2 * 0.4 + f * 0.55 - 0.25) * saturate(f * 2.0));
                c = lerp(c, _FoamColor.rgb * (ambient * 0.9 + L.color * 0.45), foam * 0.9);

                c += _Flash * half3(0.55, 0.62, 0.78) * (0.25 + F);
                c = MixFog(c, i.fogFactor);
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            struct A { float4 positionOS : POSITION; };
            float4 v(A i) : SV_POSITION { return TransformObjectToHClip(i.positionOS.xyz); }
            half f() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct W { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; };
            W v(A i) { W o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.n = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 f(W i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
