using Mediator;

namespace SSSKL.Application.Features.Users.Stats;

internal sealed class StartStatsRecalculationHandler(StatsRecalculationJob job)
    : IRequestHandler<StartStatsRecalculationCommand, StartStatsRecalculationResult>
{
    public ValueTask<StartStatsRecalculationResult> Handle(StartStatsRecalculationCommand request, CancellationToken cancellationToken)
    {
        var (status, started) = job.StartRecalculateAll(request.StartedByUserId);
        return ValueTask.FromResult(new StartStatsRecalculationResult(status, started));
    }
}
