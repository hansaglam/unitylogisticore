// G4 (docs/release/giris.md option A): Sign in with Apple through Apple's AuthenticationServices, for Firebase Auth.
// The C# side (AppleNativeTokenSource) passes the SHA-256 of a fresh nonce; the identity token comes back once
// through the callback. Nothing is logged and nothing is stored here: no token, no e-mail, no user id.
// No name or e-mail scope is asked for: the game needs neither.

#import <AuthenticationServices/AuthenticationServices.h>
#import <UIKit/UIKit.h>

extern "C" UIWindow* UnityGetMainWindow();

// status: 0 token, 1 cancelled, 2 failed, 3 unavailable (before iOS 13)
typedef void (*LCAppleSignInCallback)(int status, const char* identityToken);

API_AVAILABLE(ios(13.0))
@interface LCAppleSignInDelegate : NSObject <ASAuthorizationControllerDelegate, ASAuthorizationControllerPresentationContextProviding>
@property (nonatomic, assign) LCAppleSignInCallback callback;
@property (nonatomic, strong) ASAuthorizationController* controller;
@end

static id _lcAppleSignInCurrent = nil;

static void LCAppleSignInFinish(LCAppleSignInCallback callback, int status, NSString* token)
{
    _lcAppleSignInCurrent = nil;
    if (callback != NULL)
        callback(status, token != nil ? [token UTF8String] : "");
}

@implementation LCAppleSignInDelegate

- (void)authorizationController:(ASAuthorizationController*)controller didCompleteWithAuthorization:(ASAuthorization*)authorization
API_AVAILABLE(ios(13.0))
{
    LCAppleSignInCallback callback = self.callback;
    self.callback = NULL;
    NSString* token = nil;
    if ([authorization.credential isKindOfClass:[ASAuthorizationAppleIDCredential class]])
    {
        ASAuthorizationAppleIDCredential* credential = (ASAuthorizationAppleIDCredential*)authorization.credential;
        if (credential.identityToken != nil)
            token = [[NSString alloc] initWithData:credential.identityToken encoding:NSUTF8StringEncoding];
    }

    LCAppleSignInFinish(callback, token.length > 0 ? 0 : 2, token);
}

- (void)authorizationController:(ASAuthorizationController*)controller didCompleteWithError:(NSError*)error
API_AVAILABLE(ios(13.0))
{
    LCAppleSignInCallback callback = self.callback;
    self.callback = NULL;
    LCAppleSignInFinish(callback, error.code == ASAuthorizationErrorCanceled ? 1 : 2, nil);
}

- (ASPresentationAnchor)presentationAnchorForAuthorizationController:(ASAuthorizationController*)controller
API_AVAILABLE(ios(13.0))
{
    return UnityGetMainWindow();
}

@end

extern "C"
{
    int LCAppleSignInAvailable()
    {
        if (@available(iOS 13.0, *))
            return 1;
        return 0;
    }

    void LCAppleSignInStart(const char* hashedNonce, LCAppleSignInCallback callback)
    {
        if (@available(iOS 13.0, *))
        {
            if (_lcAppleSignInCurrent != nil || hashedNonce == NULL)
            {
                if (callback != NULL)
                    callback(2, "");
                return;
            }

            ASAuthorizationAppleIDRequest* request = [[[ASAuthorizationAppleIDProvider alloc] init] createRequest];
            request.requestedScopes = @[];
            request.nonce = [NSString stringWithUTF8String:hashedNonce];
            LCAppleSignInDelegate* handler = [[LCAppleSignInDelegate alloc] init];
            handler.callback = callback;
            handler.controller = [[ASAuthorizationController alloc] initWithAuthorizationRequests:@[request]];
            handler.controller.delegate = handler;
            handler.controller.presentationContextProvider = handler;
            _lcAppleSignInCurrent = handler;
            [handler.controller performRequests];
            return;
        }

        if (callback != NULL)
            callback(3, "");
    }
}
