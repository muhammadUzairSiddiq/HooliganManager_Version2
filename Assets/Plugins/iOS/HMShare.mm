// Share sheet for the dev log (iOS). Called by DevLog.cs: _HM_ShareText("log text").
#import <UIKit/UIKit.h>

extern "C" void _HM_ShareText(const char *text)
{
    NSString *s = [NSString stringWithUTF8String:text ? text : ""];
    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController *root = UIApplication.sharedApplication.keyWindow.rootViewController;
        while (root.presentedViewController) root = root.presentedViewController;
        UIActivityViewController *vc = [[UIActivityViewController alloc] initWithActivityItems:@[s] applicationActivities:nil];
        if (vc.popoverPresentationController) { // iPad needs an anchor
            vc.popoverPresentationController.sourceView = root.view;
            vc.popoverPresentationController.sourceRect = CGRectMake(root.view.bounds.size.width / 2, root.view.bounds.size.height / 2, 1, 1);
        }
        [root presentViewController:vc animated:YES completion:nil];
    });
}
