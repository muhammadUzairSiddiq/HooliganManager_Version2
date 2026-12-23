#import <Foundation/Foundation.h>

// 24 Dec: thermal state for AdaptiveQuality (0 nominal, 1 fair, 2 serious, 3 critical).
extern "C" int HM_ThermalState()
{
    return (int)[NSProcessInfo processInfo].thermalState;
}
