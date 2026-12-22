using Mediator;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Settings.Queries.GetGlobalSetting;

internal sealed class GetGlobalSettingHandler(IGlobalSettingRepository globalSettingRepository)
    : IRequestHandler<GetGlobalSettingQuery, GlobalSettingDto?>
{
    public async ValueTask<GlobalSettingDto?> Handle(GetGlobalSettingQuery request, CancellationToken cancellationToken)
    {
        // The key lists and the settings store both ignore case, so emailsmtppassword is EmailSmtpPassword
        EnsureReadable(request.Key, request);

        // A missing setting is a normal state (nothing configured yet), not an error
        var setting = await globalSettingRepository.GetByKey(request.Key);
        if (setting is null)
            return null;

        // Check the stored key too, in case the store matched a key the lists spell differently
        EnsureReadable(setting.Key, request);

        return new GlobalSettingDto
        {
            Key = setting.Key,
            Value = setting.Value,
            UpdatedOn = setting.UpdatedOn
        };
    }

    private static void EnsureReadable(string key, GetGlobalSettingQuery request)
    {
        if (GlobalSettingsKeys.WriteOnlyKeys.Contains(key))
            throw new UnauthorizedAccessException("This setting can't be read through the API.");

        if (!request.IsSignedIn && !GlobalSettingsKeys.AnonymousReadableKeys.Contains(key))
            throw new UnauthorizedAccessException("Sign in to read this setting.");

        if (GlobalSettingsKeys.SensitiveKeys.Contains(key) && !request.IsAdmin)
            throw new UnauthorizedAccessException("Only admins can read this setting.");
    }
}
