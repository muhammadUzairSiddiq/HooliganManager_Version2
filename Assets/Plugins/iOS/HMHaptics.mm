// Haptic feedback bridge for iOS (UIImpactFeedbackGenerator). Called by Haptics.cs. style: 0 light, 1 medium, 2 heavy.
#import <UIKit/UIKit.h>

extern "C" void _HM_Haptic(int style)
{
    if (@available(iOS 10.0, *))
    {
        UIImpactFeedbackStyle s = style <= 0 ? UIImpactFeedbackStyleLight : (style == 1 ? UIImpactFeedbackStyleMedium : UIImpactFeedbackStyleHeavy);
        UIImpactFeedbackGenerator *g = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
        [g prepare];
        [g impactOccurred];
    }
}
