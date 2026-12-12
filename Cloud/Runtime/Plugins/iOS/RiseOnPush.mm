#import <UIKit/UIKit.h>
#import <UserNotifications/UserNotifications.h>
#import <FirebaseCore/FirebaseCore.h>
#import <FirebaseMessaging/FirebaseMessaging.h>
#import <FirebaseInstallations/FirebaseInstallations.h>

// This header is supplied by the pinned Unity Mobile Notifications package.
// PushIosPostprocess adds its exported directory to the framework header search path.
#import "UnityNotificationManager.h"

static int ROInstallNotificationDelegate(const char *phase) {
    UnityNotificationManager *manager = [UnityNotificationManager sharedInstance];
    if (!manager) {
        NSLog(@"ROPush delegate phase=%s error=UnityNotificationManager unavailable", phase ?: "unknown");
        return 0;
    }
    UNUserNotificationCenter *center = [UNUserNotificationCenter currentNotificationCenter];
    center.delegate = manager;
    NSLog(@"ROPush delegate phase=%s owner=UnityNotificationManager", phase ?: "unknown");
    return center.delegate == manager ? 1 : 0;
}

// Install before managed Boot so an early remote response is retained by Unity's manager.
__attribute__((constructor)) static void ROPushNativeLaunch() {
    dispatch_async(dispatch_get_main_queue(), ^{ ROInstallNotificationDelegate("launch"); });
}

static NSMutableDictionary<NSNumber *, NSNumber *> *ROOperations;
static NSMutableDictionary<NSNumber *, NSString *> *ROValues;
static int RONextOperation;

extern "C" {
int ROPushEnsureNotificationDelegate(const char *phase) { return ROInstallNotificationDelegate(phase); }

int ROPushFirebaseReady() { return [FIRApp defaultApp] != nil; }

int ROPushUsesDarkAppearance() {
    return UIScreen.mainScreen.traitCollection.userInterfaceStyle == UIUserInterfaceStyleDark;
}

void ROPushRegisterAPNS() {
    if (![FIRApp defaultApp]) return;
    (void)[FIRMessaging messaging];
    [[UIApplication sharedApplication] registerForRemoteNotifications];
}

int ROPushAPNSReady() {
    return [FIRApp defaultApp] && [FIRMessaging messaging].APNSToken != nil;
}

int ROPushBegin(int operation, const char *topic) {
    if (!ROOperations) {
        ROOperations = [NSMutableDictionary new];
        ROValues = [NSMutableDictionary new];
    }

    int request = ++RONextOperation;
    NSNumber *key = @(request);
    ROOperations[key] = @0;

    void (^finish)(NSString *, NSError *) = ^(NSString *value, NSError *error) {
        dispatch_async(dispatch_get_main_queue(), ^{
            if (!ROOperations[key]) return;
            ROOperations[key] = error ? @(error.code > 0 ? -error.code : (error.code == 0 ? -1 : error.code)) : @1;
            if (value) ROValues[key] = value;
        });
    };
    void (^completion)(NSError *) = ^(NSError *error) { finish(nil, error); };
    if (![FIRApp defaultApp]) { ROOperations[key] = @(-1); return request; }
    FIRMessaging *messaging = [FIRMessaging messaging];
    NSString *name = topic ? [NSString stringWithUTF8String:topic] : nil;
    switch (operation) {
        case 0: {
            if (!messaging.APNSToken) { ROOperations[key] = @(-1); break; }
            [messaging registerWithCompletion:completion];
            break;
        }
        case 1: [messaging subscribeToTopic:name completion:completion]; break;
        case 2: [messaging unsubscribeFromTopic:name completion:completion]; break;
        case 3: [messaging unregisterWithCompletion:completion]; break;
        case 4:
            [[FIRInstallations installations] installationIDWithCompletion:finish];
            break;
        default: ROOperations[key] = @(-1); break;
    }
    return request;
}

int ROPushStatus(int request) {
    return ROOperations[@(request)].intValue;
}

const char *ROPushValue(int request) {
    return ROValues[@(request)].UTF8String;
}

void ROPushForget(int request) {
    [ROOperations removeObjectForKey:@(request)];
    [ROValues removeObjectForKey:@(request)];
}

const char *ROPushInstallationDirectory() {
    static NSString *path;
    if (path) return path.UTF8String;
    NSFileManager *files = [NSFileManager defaultManager];
    NSURL *base = [files URLForDirectory:NSApplicationSupportDirectory inDomain:NSUserDomainMask
                      appropriateForURL:nil create:YES error:nullptr];
    NSURL *directory = [base URLByAppendingPathComponent:@"RiseOnPush" isDirectory:YES];
    if (!directory || ![files createDirectoryAtURL:directory withIntermediateDirectories:YES attributes:nil error:nullptr] ||
        ![directory setResourceValue:@YES forKey:NSURLIsExcludedFromBackupKey error:nullptr]) return nullptr;
    path = [directory.path copy];
    return path.UTF8String;
}
}
