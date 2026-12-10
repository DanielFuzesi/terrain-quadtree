#ifndef TERRAIN_LEAF_STRUCTURES_INCLUDED
#define TERRAIN_LEAF_STRUCTURES_INCLUDED

struct appdata {
    uint instanceID : SV_InstanceID;
    float4 vertex : POSITION;
    float2 uv : TEXCOORD0;
};

struct VS_OUTPUT {
    float4 worldPos : INTERNALTESSPOS;
    float2 uv : TEXCOORD0;
    float3 objectPos : TEXCOORD1;
    uint key_id : TEXCOORD2;
    float scale : TEXCOORD3;
};

struct HS_OUTPUT {
    float4 worldPos : POSITION;
    float2 uv : TEXCOORD0;
    float3 objectPos : TEXCOORD1;
    uint key_id : TEXCOORD2;
};

struct TessellationFactors {
    float edge[4] : SV_TessFactor;
    float inside[2] : SV_InsideTessFactor;
};

#endif
