#if defined(__OBJC__)
#import <TargetConditionals.h>
#if TARGET_OS_IOS
#import <UIKit/UIKit.h>

extern "C" void _WormWakeImpactHaptic(int style)
{
    UIImpactFeedbackStyle feedbackStyle = UIImpactFeedbackStyleLight;
    if (style == 1)
    {
        feedbackStyle = UIImpactFeedbackStyleMedium;
    }
    else if (style >= 2)
    {
        feedbackStyle = UIImpactFeedbackStyleHeavy;
    }

    dispatch_async(dispatch_get_main_queue(), ^{
        UIImpactFeedbackGenerator *generator = [[UIImpactFeedbackGenerator alloc] initWithStyle:feedbackStyle];
        [generator prepare];
        [generator impactOccurred];
    });
}
#else
extern "C" void _WormWakeImpactHaptic(int style) {}
#endif
#endif
