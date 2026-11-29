#pragma once

#include <Security/Security.h>

// File-based keychains can prompt for ACL authorization outside LocalAuthentication.
#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Wdeprecated-declarations"

static inline OSStatus LumiBarBeginSilentKeychainOperation(Boolean *previous) {
    OSStatus status = SecKeychainGetUserInteractionAllowed(previous);
    return status == errSecSuccess ? SecKeychainSetUserInteractionAllowed(false) : status;
}

static inline void LumiBarEndSilentKeychainOperation(Boolean previous) {
    SecKeychainSetUserInteractionAllowed(previous);
}

#pragma clang diagnostic pop
