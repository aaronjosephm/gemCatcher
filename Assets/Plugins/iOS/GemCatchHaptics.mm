#import <UIKit/UIKit.h>

extern "C" void GemCatchPerfectImpact()
{
    static UIImpactFeedbackGenerator *impact;
    if (!impact)
        impact = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
    [impact impactOccurred];
    [impact prepare];
}
