using Ganss.Xss;
using MediatR;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.Settings.Commands.UpdateGlobalSetting;

internal sealed class UpdateGlobalSettingHandler(IGlobalSettingRepository globalSettingRepository, IAuditLog auditLog)
    : IRequestHandler<UpdateGlobalSettingCommand>
{
    public async Task Handle(UpdateGlobalSettingCommand request, CancellationToken cancellationToken)
    {
        // Sensitive keys (API keys, passwords) are stored verbatim
        var sensitive = GlobalSettingsKeys.SensitiveKeys.Contains(request.Key);
        var value = sensitive
            ? request.Value
            : new HtmlSanitizer().Sanitize(request.Value);

        var previous = (await globalSettingRepository.GetByKey(request.Key))?.Value;
        await globalSettingRepository.Upsert(request.Key, value);

        if (previous == value) return;
        // Secrets never go in the log, only that they changed.
        await auditLog.RecordAsync(new AuditRecord(AuditActions.SettingUpdated, "GlobalSetting", request.Key, request.Key)
        {
            Before = new { value = sensitive ? Mask(previous) : previous },
            After = new { value = sensitive ? Mask(value) : value }
        }, cancellationToken);
    }

    private static string? Mask(string? value) => string.IsNullOrEmpty(value) ? value : "••••••";
}
