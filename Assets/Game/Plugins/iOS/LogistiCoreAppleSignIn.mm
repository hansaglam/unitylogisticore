// G4 (docs/release/giris.md option A): Sign in with Apple through Apple's AuthenticationServices, for Firebase Auth.
// The C# side (AppleNativeTokenSource) passes the SHA-256 of a fresh nonce; the identity token comes back once
// through the callback. Nothing is logged and nothing is stored here: no token, no e-mail, no user id.
// No name or e-mail scope is asked for: the game needs neither.
// ACCOUNT_CONTRACT "Apple token iptali": before an account is deleted the player confirms once more with Apple, and Firebase's
// own iOS library ends the app's link to the Apple account with the fresh authorization code
// (firebase.google.com/docs/auth/ios/apple, "Token revocation"). Its Unity library has no such call.

#import <AuthenticationServices/AuthenticationServices.h>
#import <UIKit/UIKit.h>
#import <objc/runtime.h>

extern "C" UIWindow* UnityGetMainWindow();

// status: 0 token, 1 cancelled, 2 failed, 3 unavailable (before iOS 13), 4 Apple's sheet ended without an answer (a deletion only)
typedef void (*LCAppleSignInCallback)(int status, const char* identityToken);

API_AVAILABLE(ios(13.0))
@interface LCAppleSignInDelegate : NSObject <ASAuthorizationControllerDelegate, ASAuthorizationControllerPresentationContextProviding>
@property (nonatomic, assign) LCAppleSignInCallback callback;
@property (nonatomic, strong) ASAuthorizationController* controller;
// The fresh authorization code goes to Firebase to be revoked; no token comes back.
@property (nonatomic, assign) BOOL revokes;
@end

static id _lcAppleSignInCurrent = nil;

// A deletion waits behind the revocation: after this long it goes on without it.
static const int64_t LCAppleRevokeSeconds = 15;

static void LCAppleSignInFinish(LCAppleSignInCallback callback, int status, NSString* token)
{
    _lcAppleSignInCurrent = nil;
    if (callback != NULL)
        callback(status, token != nil ? [token UTF8String] : "");
}

// [[FIRAuth auth] revokeTokenWithAuthorizationCode:completion:], found by name: this file builds without Firebase's headers,
// and a Firebase library without the call is a failure here, never a crash.
static void LCAppleRevoke(LCAppleSignInCallback callback, NSData* codeData)
{
    NSString* code = codeData != nil ? [[NSString alloc] initWithData:codeData encoding:NSUTF8StringEncoding] : nil;
    Class authClass = NSClassFromString(@"FIRAuth");
    SEL shared = NSSelectorFromString(@"auth");
    SEL revoke = NSSelectorFromString(@"revokeTokenWithAuthorizationCode:completion:");
    id auth = nil;
    if (authClass != Nil && [authClass respondsToSelector:shared])
        auth = ((id (*)(id, SEL))[authClass methodForSelector:shared])(authClass, shared);
    if (code.length == 0 || auth == nil || ![auth respondsToSelector:revoke])
    {
        LCAppleSignInFinish(callback, 2, nil);
        return;
    }

    __block BOOL answered = NO;
    void (^finish)(int) = ^(int status) {
        if (answered)
            return;
        answered = YES;
        LCAppleSignInFinish(callback, status, nil);
    };
    void (^completion)(NSError*) = ^(NSError* error) {
        int status = error == nil ? 0 : 2;
        dispatch_async(dispatch_get_main_queue(), ^{ finish(status); });
    };
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, LCAppleRevokeSeconds * NSEC_PER_SEC), dispatch_get_main_queue(), ^{ finish(2); });
    ((void (*)(id, SEL, NSString*, void (^)(NSError*)))[auth methodForSelector:revoke])(auth, revoke, code, completion);
}

// FirebaseAuth 12.19.0, OAuthProvider.swift: credentialWithProviderID:IDToken:rawNonce:accessToken: takes its access token
// as a Swift "String", not "String?". Firebase's Unity library calls it with nil for Apple (Apple gives no access token),
// the nil becomes "", the request carries an empty access_token and the server refuses the sign-in
// (firebase-cpp-sdk #1954, firebase-ios-sdk #17097). Until the library is raised, that one call goes to
// credentialWithProviderID:IDToken:rawNonce: when there is a nonce and no access token; every other call is the library's
// own. Found by name, as above: a library without either method is left as it is, never a crash.
static IMP _lcAppleCredentialOriginal = NULL;

static id LCAppleCredentialWithoutEmptyToken(id self, SEL _cmd, NSString* providerID, NSString* idToken, NSString* rawNonce, NSString* accessToken)
{
    if (accessToken.length == 0 && rawNonce.length > 0)
    {
        SEL plain = NSSelectorFromString(@"credentialWithProviderID:IDToken:rawNonce:");
        if ([self respondsToSelector:plain])
            return ((id (*)(id, SEL, NSString*, NSString*, NSString*))[self methodForSelector:plain])(self, plain, providerID, idToken, rawNonce);
    }

    return ((id (*)(id, SEL, NSString*, NSString*, NSString*, NSString*))_lcAppleCredentialOriginal)(self, _cmd, providerID, idToken, rawNonce, accessToken);
}

extern "C" void LCAppleCredentialPatch()
{
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        Class provider = NSClassFromString(@"FIROAuthProvider");
        if (provider == Nil)
            return;
        Method full = class_getClassMethod(provider, NSSelectorFromString(@"credentialWithProviderID:IDToken:rawNonce:accessToken:"));
        Method plain = class_getClassMethod(provider, NSSelectorFromString(@"credentialWithProviderID:IDToken:rawNonce:"));
        if (full == NULL || plain == NULL)
            return;
        _lcAppleCredentialOriginal = method_getImplementation(full);
        method_setImplementation(full, (IMP)LCAppleCredentialWithoutEmptyToken);
    });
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
        if (self.revokes)
        {
            LCAppleRevoke(callback, credential.authorizationCode);
            return;
        }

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
    // A phone without an Apple account ends the sheet with another code than "cancelled": the player has not said yes either.
    LCAppleSignInFinish(callback, error.code == ASAuthorizationErrorCanceled ? 1 : self.revokes ? 4 : 2, nil);
}

- (ASPresentationAnchor)presentationAnchorForAuthorizationController:(ASAuthorizationController*)controller
API_AVAILABLE(ios(13.0))
{
    return UnityGetMainWindow();
}

@end

static void LCAppleSignInBegin(const char* hashedNonce, BOOL revokes, LCAppleSignInCallback callback)
{
    // Every Apple credential starts here, so the library is put right before it is asked for one.
    LCAppleCredentialPatch();
    if (@available(iOS 13.0, *))
    {
        if (_lcAppleSignInCurrent != nil || hashedNonce == NULL)
        {
            if (callback != NULL)
                callback(revokes ? 4 : 2, "");
            return;
        }

        ASAuthorizationAppleIDRequest* request = [[[ASAuthorizationAppleIDProvider alloc] init] createRequest];
        request.requestedScopes = @[];
        request.nonce = [NSString stringWithUTF8String:hashedNonce];
        LCAppleSignInDelegate* handler = [[LCAppleSignInDelegate alloc] init];
        handler.callback = callback;
        handler.revokes = revokes;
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
        LCAppleSignInBegin(hashedNonce, NO, callback);
    }

    // status: 0 the link to the Apple account ended, 1 cancelled, 2 confirmed but not ended, 3 unavailable, 4 not confirmed
    void LCAppleRevokeStart(const char* hashedNonce, LCAppleSignInCallback callback)
    {
        LCAppleSignInBegin(hashedNonce, YES, callback);
    }
}
