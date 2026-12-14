using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using SSSKL.Domain.Constants;
using SSSKL.Web.Test.Integration.Infrastructure;

namespace SSSKL.Web.Test.Integration;

/// <summary>
/// Setting keys are looked up case-insensitively, so the protected-key checks must ignore case too:
/// <c>/globalsettings/emailsmtppassword</c> once returned the SMTP password to anyone.
/// </summary>
[TestClass]
public class GlobalSettingsSecurityIntegrationTests : IntegrationTestBase
{
    private static SssklWebApplicationFactory _factory = null!;
    protected override SssklWebApplicationFactory Factory => _factory;

    [ClassInitialize]
    public static void Initialize(TestContext _) => _factory = new SssklWebApplicationFactory();

    [ClassCleanup]
    public static async Task Cleanup() => await _factory.DisposeAsync();

    private static IEnumerable<object[]> WriteOnlyVariants() =>
        GlobalSettingsKeys.WriteOnlyKeys.SelectMany(Casings).Select(k => new object[] { k });

    private static IEnumerable<object[]> SensitiveVariants() =>
        GlobalSettingsKeys.SensitiveKeys.SelectMany(Casings).Select(k => new object[] { k });

    private static IEnumerable<string> Casings(string key) =>
        new[] { key, key.ToLowerInvariant(), key.ToUpperInvariant(), char.ToLowerInvariant(key[0]) + key[1..] }.Distinct();

    private async Task SeedSecretsAsync()
    {
        foreach (var key in GlobalSettingsKeys.SensitiveKeys)
            await SeedGlobalSettingAsync(key, $"secret-{key}");
    }

    [TestMethod]
    [DynamicData(nameof(SensitiveVariants))]
    public async Task Anonymous_CannotReadSensitiveKey_InAnyCasing(string key)
    {
        await SeedSecretsAsync();

        var response = await AnonymousClient().GetAsync($"/api/v1/globalsettings/{key}", CT);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, await Describe(response));
        (await response.Content.ReadAsStringAsync(CT)).Should().NotContain("secret-");
    }

    [TestMethod]
    [DynamicData(nameof(SensitiveVariants))]
    public async Task Member_CannotReadSensitiveKey_InAnyCasing(string key)
    {
        await SeedSecretsAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.User);

        var response = await client.GetAsync($"/api/v1/globalsettings/{key}", CT);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, await Describe(response));
        (await response.Content.ReadAsStringAsync(CT)).Should().NotContain("secret-");
    }

    [TestMethod]
    [DynamicData(nameof(WriteOnlyVariants))]
    public async Task Admin_CannotReadWriteOnlyKey_InAnyCasing(string key)
    {
        await SeedSecretsAsync();
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.Admin);

        var response = await client.GetAsync($"/api/v1/globalsettings/{key}", CT);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, await Describe(response));
        (await response.Content.ReadAsStringAsync(CT)).Should().NotContain("secret-");
    }

    [TestMethod]
    public async Task Admin_WritingKeyInOtherCasing_UpdatesTheOneRowAndMasksTheAuditLog()
    {
        var (client, _) = await CreateAuthenticatedClientAsync(Roles.Admin);
        await SeedGlobalSettingAsync(GlobalSettingsKeys.EmailSmtpUsername, "old-user");

        var response = await client.PutAsJsonAsync("/api/v1/globalsettings/emailsmtpusername", new { value = "new-user" }, CT);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, await Describe(response));

        var rows = await WithDbAsync(db => db.GlobalSetting.AsNoTracking()
            .Where(s => s.Key.ToLower() == "emailsmtpusername").ToListAsync(CT));
        rows.Should().ContainSingle();
        rows[0].Key.Should().Be(GlobalSettingsKeys.EmailSmtpUsername);
        rows[0].Value.Should().Be("new-user");

        var audit = await WithDbAsync(db => db.AuditEntry.AsNoTracking()
            .Where(a => a.Action == AuditActions.SettingUpdated && a.TargetId == GlobalSettingsKeys.EmailSmtpUsername)
            .ToListAsync(CT));
        audit.Should().NotBeEmpty();
        audit.Should().AllSatisfy(a => (a.Before + a.After).Should().NotContain("new-user").And.NotContain("old-user"));
    }
}
