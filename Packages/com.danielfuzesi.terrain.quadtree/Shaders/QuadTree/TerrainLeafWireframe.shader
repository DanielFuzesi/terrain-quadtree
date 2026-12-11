// Debug view: the tessellated triangles of the terrain leaves as thin anti-aliased lines. Drawn by TerrainWireframe
// as a second draw of the same leaves after the terrain, so the terrain's own shader is never changed. The vertex,
// hull and domain stages are the shared leaf stages (TerrainLeafStages.hlsl), so the triangles are the terrain's
// triangles; a geometry stage gives each triangle its barycentrics and the lines are measured in screen pixels.
Shader "DanielFuzesi/Terrain Quadtree/Leaf Wireframe"
{
    Properties
    {
        _WireColour ("Line colour", Color) = (0.40, 0.49, 0.58, 1)
        _WireFillColour ("Fill colour", Color) = (0.79, 0.83, 0.86, 1)
        _WireWidth ("Line width (pixels)", Range(0.5, 4)) = 1
        _WireOpacity ("Opacity", Range(0, 1)) = 1
        _WireFill ("Fill (0 lines over the terrain, 1 lines on the fill colour)", Range(0, 1)) = 0
        _WireFadeStart ("Fade start (fraction of covered distance)", Range(0, 0.95)) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Wireframe"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            // The terrain draw computes the same positions in another program: pull the lines towards the camera
            // so rounding differences never hide them.
            Offset -1, -1
            // Premultiplied alpha.
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 5.0
            #pragma require tessellation geometry
            #pragma vertex wire_vert
            #pragma hull wire_hull
            #pragma domain wire_domain
            #pragma geometry wire_geom
            #pragma fragment wire_frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "TerrainLeafStages.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _WireColour;
                float4 _WireFillColour;
                float _WireWidth;
                float _WireOpacity;
                float _WireFill;
                float _WireFadeStart;
            CBUFFER_END

            // Set by the quadtree manager: distance the terrain always reaches from the camera.
            float terrain_covered_distance;
            // Global, 0 to 1: tints the fill of each level of detail with its own pastel colour, as in Leaf Debug.
            float _TerrainLeafLodTint;

            struct WireDomainOutput
            {
                float4 positionCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                nointerpolation uint level : TEXCOORD1;
            };

            struct WireFragmentInput
            {
                float4 positionCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 barycentric : TEXCOORD1;
                nointerpolation uint level : TEXCOORD2;
            };

            VS_OUTPUT wire_vert(appdata v)
            {
                return terrain_leaf_vertex(v);
            }

            [domain("quad")]
            [outputcontrolpoints(4)]
            [outputtopology("triangle_cw")]
            [partitioning("integer")]
            [patchconstantfunc("CalculateTessellationFactors")]
            HS_OUTPUT wire_hull(InputPatch<VS_OUTPUT, 4> patchVS, uint id : SV_OutputControlPointID)
            {
                return terrain_leaf_hull(patchVS, id);
            }

            [domain("quad")]
            WireDomainOutput wire_domain(TessellationFactors f, float2 uv : SV_DomainLocation, OutputPatch<HS_OUTPUT, 4> patch)
            {
                WireDomainOutput o;
                float2 texUV;
                float3 worldPos = terrain_leaf_domain_position(patch, uv, texUV);
                o.positionCS = TransformWorldToHClip(worldPos);
                o.worldPos = worldPos;
                // Same level formula as the Leaf Debug shader.
                o.level = (uint)round(-log2(distance(patch[0].worldPos.xz, patch[3].worldPos.xz) * (plane_size * 0.5f) / quadtree_size));
                return o;
            }

            [maxvertexcount(3)]
            void wire_geom(triangle WireDomainOutput input[3], inout TriangleStream<WireFragmentInput> stream)
            {
                [unroll]
                for (uint c = 0; c < 3; c++)
                {
                    WireFragmentInput o;
                    o.positionCS = input[c].positionCS;
                    o.worldPos = input[c].worldPos;
                    o.barycentric = float3(c == 0, c == 1, c == 2);
                    o.level = input[c].level;
                    stream.Append(o);
                }
            }

            float4 wire_frag(WireFragmentInput i) : SV_Target
            {
                // Distance to the nearest edge in pixels; half the line lies on each side of an edge.
                float3 pixels = i.barycentric / max(fwidth(i.barycentric), 1e-6);
                float edge = min(pixels.x, min(pixels.y, pixels.z));
                float halfWidth = 0.5 * _WireWidth;
                float wire = 1 - smoothstep(halfWidth - 0.5, halfWidth + 0.5, edge);

                // Fade out with the terrain, so the far rings do not turn into a solid band.
                float coverage = max(min(terrain_covered_distance, _ProjectionParams.z), 1);
                float fade = smoothstep(_WireFadeStart, 1, length(i.worldPos - GetCameraPositionWS()) / coverage);
                wire *= 1 - fade;

                // Same palette as the Leaf Debug shader.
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
                float3 fill = lerp(_WireFillColour.rgb, SRGBToLinear(palette[i.level % 8]), 0.7 * saturate(_TerrainLeafLodTint) * (1 - fade));

                // Lines over the fill, premultiplied, then the whole layer scaled by the opacity.
                float fillAlpha = saturate(_WireFill);
                float3 colour = _WireColour.rgb * wire + fill * fillAlpha * (1 - wire);
                float alpha = wire + fillAlpha * (1 - wire);
                return float4(colour, alpha) * saturate(_WireOpacity);
            }
            ENDHLSL
        }
    }
}
