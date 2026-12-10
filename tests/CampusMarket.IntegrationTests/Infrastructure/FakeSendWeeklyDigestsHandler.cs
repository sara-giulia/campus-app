using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Features.WeeklyDigest.SendWeeklyDigests;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Stands in for the weekly digest run: fails, throws, or reports some or no emails, and counts its calls.
// It never touches the database.
public sealed class FakeSendWeeklyDigestsHandler(FakeSendWeeklyDigestsHandler.Behaviour behaviour)
    : ICommandHandler<SendWeeklyDigestsCommand, int>
{
    public const int Sent = 3;

    public enum Behaviour
    {
        ReturnFailure,
        Throw,
        ReturnSent,
        ReturnZero
    }

    private int _calls;

    public int Calls => Volatile.Read(ref _calls);

    public Task<Result<int>> HandleAsync(SendWeeklyDigestsCommand command, CancellationToken ct)
    {
        Interlocked.Increment(ref _calls);

        return behaviour switch
        {
            Behaviour.ReturnFailure => Task.FromResult(
                Result<int>.Failure(Error.Validation("Test.Failure", "Digest run failed on purpose."))),
            Behaviour.Throw => throw new InvalidOperationException("Digest run failed on purpose."),
            Behaviour.ReturnSent => Task.FromResult<Result<int>>(Sent),
            _ => Task.FromResult<Result<int>>(0)
        };
    }
}
