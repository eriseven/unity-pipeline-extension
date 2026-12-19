// Disposable AppKit fixture. Launch only from Test-UpeMacHost.ps1.
#import <AppKit/AppKit.h>
#import <unistd.h>

static NSString *mode;
static NSWindow *owner;
static NSAlert *active;

static void record(NSString *value) {
    puts(value.UTF8String);
    fflush(stdout);
}

@interface SlowButton : NSObject
- (void)cancel:(id)sender;
@end
@implementation SlowButton
- (void)cancel:(id)sender {
    record(@"cancel");
    sleep(12);
    record(@"resumed");
}
@end

static void present(BOOL next) {
    active = [NSAlert new];
    active.messageText = next ? @"UPE Next" : @"UPE Test";
    active.informativeText = @"Disposable question";
    [active addButtonWithTitle:@"OK"];
    NSButton *cancel = [active addButtonWithTitle:@"Cancel"];
    static SlowButton *handler;
    if ([mode isEqualToString:@"slow"]) {
        handler = [SlowButton new];
        cancel.target = handler;
        cancel.action = @selector(cancel:);
    }
    void (^complete)(NSModalResponse) = ^(NSModalResponse response) {
        record(response == NSAlertSecondButtonReturn ? @"cancel" : @"other");
        if (!next && [mode isEqualToString:@"follow"]) present(YES);
        else active = nil;
    };
    record(@"ready");
    if ([mode isEqualToString:@"sheet"]) {
        [active beginSheetModalForWindow:owner completionHandler:complete];
    } else {
        NSModalResponse response = [active runModal];
        [active.window orderOut:nil];
        complete(response);
    }
}

int main(int argc, const char *argv[]) {
    @autoreleasepool {
        if (argc != 2) return 2;
        mode = [NSString stringWithUTF8String:argv[1]];
        // Independent of the main queue, including a blocked modal loop.
        int timeout = [mode isEqualToString:@"deadline"] ? 2 : 45;
        dispatch_after(dispatch_time(DISPATCH_TIME_NOW, timeout * NSEC_PER_SEC),
                       dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{
            record(@"deadline");
            _exit(0);
        });
        [NSApplication sharedApplication];
        [NSApp setActivationPolicy:NSApplicationActivationPolicyAccessory];
        // Detect even transient activation without inspecting other applications.
        [[NSNotificationCenter defaultCenter] addObserverForName:NSApplicationDidBecomeActiveNotification
            object:NSApp queue:nil usingBlock:^(NSNotification *note) { record(@"active"); }];
        [[NSNotificationCenter defaultCenter] addObserverForName:NSApplicationDidResignActiveNotification
            object:NSApp queue:nil usingBlock:^(NSNotification *note) { record(@"inactive"); }];
        if (NSApp.active) record(@"active");
        owner = [[NSWindow alloc] initWithContentRect:NSMakeRect(150, 150, 480, 250)
                                           styleMask:NSWindowStyleMaskTitled
                                             backing:NSBackingStoreBuffered defer:NO];
        owner.title = @"UPE disposable host";
        dispatch_async(dispatch_get_main_queue(), ^{
            [owner makeKeyAndOrderFront:nil];
            if (![mode isEqualToString:@"idle"]) present(NO);
            else record(@"ready");
        });
        [NSApp run];
    }
    return 0;
}
