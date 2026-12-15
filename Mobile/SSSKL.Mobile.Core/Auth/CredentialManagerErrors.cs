namespace SSSKL.Mobile.Core.Auth;

/// <summary>
/// Maps an Android Credential Manager <c>GetCredentialException</c> to the <see cref="IPasskeyAuthenticator"/>
/// contract. Goes by the exception's <c>type</c> string, not its .NET class: the callback can hand over the
/// abstract binding (<c>GetCredentialExceptionInvoker</c>) even when the user just closed the sheet.
/// </summary>
public static class CredentialManagerErrors
{
    /// <summary><c>GetCredentialCancellationException.TYPE_GET_CREDENTIAL_CANCELLATION_EXCEPTION</c>.</summary>
    public const string UserCanceledType = "android.credentials.GetCredentialException.TYPE_USER_CANCELED";

    /// <summary><c>NoCredentialException.TYPE_FRAMEWORK_TYPE_NO_CREDENTIAL</c>.</summary>
    public const string NoCredentialType = "android.credentials.GetCredentialException.TYPE_NO_CREDENTIAL";

    /// <summary>
    /// <c>GetPublicKeyCredentialDomException</c> with WebAuthn's <c>NotAllowedError</c>: the passkey provider's
    /// answer when the user closes its sheet (some providers, e.g. Google Password Manager, send this instead of
    /// a cancellation) or lets it time out. Never a fault of the app, so it counts as canceled.
    /// </summary>
    public const string NotAllowedDomType =
        "androidx.credentials.TYPE_GET_PUBLIC_KEY_CREDENTIAL_DOM_EXCEPTION/androidx.credentials.TYPE_NOT_ALLOWED_ERROR";

    public const string CancellationClassName = "androidx.credentials.exceptions.GetCredentialCancellationException";

    public const string NoCredentialClassName = "androidx.credentials.exceptions.NoCredentialException";

    public static Exception ToPasskeyException(string? type, string? javaClassName, string? message, Exception? inner = null)
    {
        if (type == UserCanceledType || type == NotAllowedDomType || javaClassName == CancellationClassName)
        {
            return new PasskeyCanceledException(message, inner);
        }
        if (type == NoCredentialType || javaClassName == NoCredentialClassName)
        {
            return new PasskeyUnavailableException(message, inner);
        }
        return new InvalidOperationException(
            $"Credential Manager failed: {javaClassName ?? "unknown"} ({type ?? "no type"}): {message}", inner);
    }
}
