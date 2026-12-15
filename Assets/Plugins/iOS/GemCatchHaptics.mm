#import <UIKit/UIKit.h>

extern "C" void GemCatchPerfectImpact(int tier)
{
    static UIImpactFeedbackGenerator *generators[3];
    int index = tier >= 5 ? 2 : (tier >= 3 ? 1 : 0);
    const UIImpactFeedbackStyle styles[] = {
        UIImpactFeedbackStyleLight, UIImpactFeedbackStyleMedium, UIImpactFeedbackStyleHeavy
    };
    if (!generators[index])
        generators[index] = [[UIImpactFeedbackGenerator alloc] initWithStyle:styles[index]];
    UIImpactFeedbackGenerator *impact = generators[index];
    if (@available(iOS 13.0, *))
        [impact impactOccurredWithIntensity:0.5 + 0.1 * tier];
    else
        [impact impactOccurred];
    [impact prepare];
}
