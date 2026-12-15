using AwesomeAssertions;
using SSSKL.Mobile.Core.Auth;

namespace SSSKL.Mobile.Test.Core.Auth;

[TestClass]
public class CredentialManagerErrorsTests
{
    [TestMethod]
    public void ToPasskeyException_CanceledType_IsCanceled()
    {
        // The Sentry report: the binding handed over GetCredentialExceptionInvoker for a closed sheet.
        var result = CredentialManagerErrors.ToPasskeyException(
            CredentialManagerErrors.UserCanceledType, "androidx.credentials.exceptions.GetCredentialExceptionInvoker", "User canceled the request");

        result.Should().BeOfType<PasskeyCanceledException>().Which.Message.Should().Be("User canceled the request");
    }

    [TestMethod]
    public void ToPasskeyException_NotAllowedDomError_IsCanceled()
    {
        // SSSKL-MOBILE-5: the provider answered a closed sheet with WebAuthn's NotAllowedError.
        var result = CredentialManagerErrors.ToPasskeyException(
            CredentialManagerErrors.NotAllowedDomType,
            "androidx.credentials.exceptions.publickeycredential.GetPublicKeyCredentialDomException",
            "User canceled the request");

        result.Should().BeOfType<PasskeyCanceledException>();
    }

    [TestMethod]
    public void ToPasskeyException_CancellationClass_IsCanceled()
    {
        CredentialManagerErrors.ToPasskeyException(null, CredentialManagerErrors.CancellationClassName, "x")
            .Should().BeOfType<PasskeyCanceledException>();
    }

    [TestMethod]
    [DataRow(CredentialManagerErrors.NoCredentialType, null)]
    [DataRow(null, CredentialManagerErrors.NoCredentialClassName)]
    public void ToPasskeyException_NoCredential_IsUnavailable(string? type, string? className)
    {
        CredentialManagerErrors.ToPasskeyException(type, className, "No credentials available")
            .Should().BeOfType<PasskeyUnavailableException>();
    }

    [TestMethod]
    public void ToPasskeyException_OtherError_IsPlatformFailureWithDetails()
    {
        var inner = new Exception("inner");

        var result = CredentialManagerErrors.ToPasskeyException(
            "android.credentials.GetCredentialException.TYPE_UNKNOWN", "androidx.credentials.exceptions.GetCredentialUnknownException", "boom", inner);

        result.Should().BeOfType<InvalidOperationException>();
        result.Message.Should().Contain("GetCredentialUnknownException").And.Contain("TYPE_UNKNOWN").And.Contain("boom");
        result.InnerException.Should().BeSameAs(inner);
    }

    [TestMethod]
    public void ToPasskeyException_NothingKnown_IsPlatformFailure()
    {
        CredentialManagerErrors.ToPasskeyException(null, null, null)
            .Should().BeOfType<InvalidOperationException>().Which.Message.Should().Contain("unknown");
    }
}
