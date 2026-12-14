using Ganss.Xss;
using Mediator;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Settings.Commands.UpdateGlobalSetting;

internal sealed class UpdateGlobalSettingHandler(IGlobalSettingRepository globalSettingRepository, IAuditLog auditLog)
    : IRequestHandler<UpdateGlobalSettingCommand>
{
    public async ValueTask<Unit> Handle(UpdateGlobalSettingCommand request, CancellationToken cancellationToken)
    {
        // Known keys are stored in their own spelling, whatever casing the request used
        var key = GlobalSettingsKeys.Normalize(request.Key);

        // Sensitive keys (API keys, passwords) are stored verbatim
        var sensitive = GlobalSettingsKeys.SensitiveKeys.Contains(key);
        var value = sensitive
            ? request.Value
            : new HtmlSanitizer().Sanitize(request.Value);

        var previous = (await globalSettingRepository.GetByKey(key))?.Value;
        await globalSettingRepository.Upsert(key, value);

        if (previous == value) return Unit.Value;
        // Secrets never go in the log, only that they changed.
        await auditLog.RecordAsync(new AuditRecord(AuditActions.SettingUpdated, "GlobalSetting", key, key)
        {
            Before = new { value = sensitive ? Mask(previous) : previous },
            After = new { value = sensitive ? Mask(value) : value }
        }, cancellationToken);

        return Unit.Value;
    }

    private static string? Mask(string? value) => string.IsNullOrEmpty(value) ? value : "••••••";
}
