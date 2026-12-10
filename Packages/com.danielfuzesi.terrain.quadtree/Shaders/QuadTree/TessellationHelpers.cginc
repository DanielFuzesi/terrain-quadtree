#ifndef TESSELLATION_HELPERS_INCLUDED
#define TESSELLATION_HELPERS_INCLUDED

#include "../Common/DistanceCalcExtensions.cginc"

float2 cam_pos_uv;
float k;
uint quadtree_size;

TessellationFactors CalculateTessellationFactors(InputPatch<VS_OUTPUT, 4> patch) {
    // Edge order
    // 0 = top
    // 1 = right
    // 2 = bottom
    // 3 = left

    TessellationFactors f;

    [unroll]
    for (uint i = 0; i < 4; i ++) {
        float2 edge1 = patch[i].worldPos.xz;
        float2 edge2 = patch[(i + 1) % 4].worldPos.xz;

        // Use xy because of the layout we get from vert shader
        float2 edgeCenter = float2(0.5 * edge1 + 0.5 * edge2);
        float dist = distance(cam_pos_uv, edgeCenter);
        float s = screenSizeAtZ(dist);

        // factor either 1 or 2
        // z is the node scale
        float factor = patch[i].scale * k * sqrt(2.0) / s;
        float binary = 1.0 + step(1.0, factor);

        f.edge[i] = binary;
        f.inside[i % 2] = binary;
    }

    return f;
}

#endif