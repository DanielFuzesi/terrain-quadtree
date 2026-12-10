// Demo terrain shader: the quadtree leaf debug shader with the shared staging colour ramp and shading.
Shader "DanielFuzesi/Terrain Quadtree/Endless Demo Terrain"
{
    Properties
    {
        _FadeColor ("Fade colour", Color) = (0.79, 0.83, 0.86, 1)
        _FadeStart ("Fade start (fraction of covered distance)", Range(0, 0.95)) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex leaf_vert
            #pragma hull leaf_hull
            #pragma domain leaf_domain
            #pragma fragment leaf_frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.danielfuzesi.terrain.quadtree/Shaders/QuadTree/TerrainLeafStages.hlsl"
            #include "DemoColourRamp.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _FadeColor;
                float _FadeStart;
            CBUFFER_END

            // Set by the quadtree manager: distance the terrain always reaches from the camera.
            float terrain_covered_distance;
            // Global, 0 or 1: tints each level of detail with its own pastel colour.
            float _TerrainLeafLodTint;

            struct LeafFragmentInput
            {
                float4 positionCS : SV_POSITION;
                float2 terrainUV : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                nointerpolation uint key_id : TEXCOORD2;
                nointerpolation uint level : TEXCOORD3;
            };

            VS_OUTPUT leaf_vert(appdata v)
            {
                return terrain_leaf_vertex(v);
            }

            [domain("quad")]
            [outputcontrolpoints(4)]
            [outputtopology("triangle_cw")]
            [partitioning("integer")]
            [patchconstantfunc("CalculateTessellationFactors")]
            HS_OUTPUT leaf_hull(InputPatch<VS_OUTPUT, 4> patchVS, uint id : SV_OutputControlPointID)
            {
                return terrain_leaf_hull(patchVS, id);
            }

            [domain("quad")]
            LeafFragmentInput leaf_domain(TessellationFactors f, float2 uv : SV_DomainLocation, OutputPatch<HS_OUTPUT, 4> patch)
            {
                LeafFragmentInput o;
                float2 texUV;
                float3 worldPos = terrain_leaf_domain_position(patch, uv, texUV);
                o.positionCS = TransformWorldToHClip(worldPos);
                o.terrainUV = texUV;
                o.worldPos = worldPos;
                o.key_id = (uint)patch[0].key_id;
                // A patch is one quad of the instance mesh, which has plane_size / 2 quads per leaf row (tessellation
                // doubles them), so a leaf of level L has patches quadtree_size * 2^-L / (plane_size / 2) wide.
                o.level = (uint)round(-log2(distance(patch[0].worldPos.xz, patch[3].worldPos.xz) * (plane_size * 0.5f) / quadtree_size));
                return o;
            }

            float4 leaf_frag(LeafFragmentInput i) : SV_Target
            {
                float3 n = unpack_terrain_normal(SampleTerrainHeightNormal(i.terrainUV, i.key_id).xy);
                // The analytic heights are smooth (shortest wavelength about 780 m), so the stored normal already
                // follows the landform and serves as the large-scale normal the colour ramp expects.
                float3 col = staging_ramp_albedo(i.worldPos.y, n);

                static const float3 palette[8] =
                {
                    float3(0xF4, 0xB6, 0xA6) / 255.0,
                    float3(0xF6, 0xD7, 0xA7) / 255.0,
                    float3(0xC9, 0xE4, 0xB4) / 255.0,
                    float3(0xA8, 0xD8, 0xE0) / 255.0,
                    float3(0xB9, 0xC3, 0xEE) / 255.0,
                    float3(0xD9, 0xB8, 0xE6) / 255.0,
                    float3(0xF2, 0xB8, 0xCF) / 255.0,
                    float3(0xBF, 0xE3, 0xD0) / 255.0
                };
                col = lerp(col, SRGBToLinear(palette[i.level % 8]), 0.7 * saturate(_TerrainLeafLodTint));

                Light l = GetMainLight();
                col = staging_shade(col, n, l.direction, l.color);

                float coverage = max(min(terrain_covered_distance, _ProjectionParams.z), 1);
                float fade = smoothstep(_FadeStart, 1, length(i.worldPos - GetCameraPositionWS()) / coverage);
                return float4(lerp(col, _FadeColor.rgb, fade), 1);
            }
            ENDHLSL
        }
    }
}
