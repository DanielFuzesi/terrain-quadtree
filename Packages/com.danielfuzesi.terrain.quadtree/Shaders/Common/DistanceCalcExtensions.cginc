#ifndef DISTANCE_CALC_EXTENSION_INCLUDED
#define DISTANCE_CALC_EXTENSION_INCLUDED

float rTan_hFOV; // tan(radians_horizontalFOV / 2)

// Distance-based screen-size function
float screenSizeAtZ(float dist) {
    return 2.0f * dist * rTan_hFOV;
}

#endif // DISTANCE_CALC_EXTENSION_INCLUDED
