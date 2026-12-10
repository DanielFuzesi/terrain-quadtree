// View projection matrix needed for correct culling
float4x4 MATRIX_VP;
float maxTerrainHeight;
StructuredBuffer<float4> _FrustumPlanes; // length = 6

// Check if point is within the values
bool within(float minV, float v, float maxV)
{
    return (v >= minV) && (v <= maxV);
}

// Calculates if a point is within the frustum, but only on the x and z axis, without height consideration
bool is_inside_frustum_2D(float2 pos, float scale)
{
    float4 aabb[4];
    aabb[0] = float4(pos.x, 0.0f, pos.y, 1.0f);
    aabb[1] = float4(pos.x + scale, 0.0f, pos.y, 1.0f);
    aabb[2] = float4(pos.x, 0.0f, pos.y + scale, 1.0f);
    aabb[3] = float4(pos.x + scale, 0.0f, pos.y + scale, 1.0f);

    bool inside = false;

    [unroll]
    for (int i = 0; i < 4; i++) {
        float4 corner = mul(MATRIX_VP, aabb[i]);
        float w = corner.w;
        float inflatedW = w * (1.0f + 0.3f);

        inside = inside || 
            within(-inflatedW, corner.x, inflatedW) &&
            within(-inflatedW, corner.y, inflatedW) &&
            within(0.0f, corner.z, w);
    }

    return inside;
}

// Calculate 3D frustum via the frustum planes
bool is_inside_frustum_3D(float2 posXZ, float scale) {
    float3 min = float3(posXZ.x, -maxTerrainHeight, posXZ.y);
    float3 max = float3(posXZ.x + scale, maxTerrainHeight, posXZ.y + scale);

    // FIRST CHECK: Box vs. Frustum Planes
    for(int i = 0; i < 6; i++) {
        uint isOut = 0;
        isOut += ((dot(_FrustumPlanes[i], float4(min, 1.0f)) < 0.0f) ? 1 : 0); // front left bottom
        isOut += ((dot(_FrustumPlanes[i], float4(max.x, min.y, min.z, 1.0f)) < 0.0f) ? 1 : 0); // front right bottom
        isOut += ((dot(_FrustumPlanes[i], float4(min.x, max.y, min.z, 1.0f)) < 0.0f) ? 1 : 0); // front left top
        isOut += ((dot(_FrustumPlanes[i], float4(max.x, max.y, min.z, 1.0f)) < 0.0f) ? 1 : 0); // front right top
        isOut += ((dot(_FrustumPlanes[i], float4(min.x, min.y, max.z, 1.0f)) < 0.0f) ? 1 : 0); // back left bottom
        isOut += ((dot(_FrustumPlanes[i], float4(max.x, min.y, max.z, 1.0f)) < 0.0f) ? 1 : 0); // back right bottom
        isOut += ((dot(_FrustumPlanes[i], float4(min.x, max.y, max.z, 1.0f)) < 0.0f) ? 1 : 0); // back left top
        isOut += ((dot(_FrustumPlanes[i], float4(max, 1.0f)) < 0.0f) ? 1 : 0); // back right top
        if(isOut==8) return false;
    }

    return true;
}
