using CampusMarket.Api.Common.CQRS;
using CampusMarket.Api.Domain.Common;
using CampusMarket.Api.Features.SavedSearches.CheckSavedSearches;

namespace CampusMarket.IntegrationTests.Infrastructure;

// Stands in for the saved search check: fails, throws, or reports some or no notifications, and counts its calls.
// It never touches the database.
public sealed class FakeCheckSavedSearchesHandler(FakeCheckSavedSearchesHandler.Behaviour behaviour)
    : ICommandHandler<CheckSavedSearchesCommand, int>
{
    public const int Notified = 2;

    public enum Behaviour
    {
        ReturnFailure,
        Throw,
        ReturnNotified,
        ReturnZero
    }

    private int _calls;

    public int Calls => Volatile.Read(ref _calls);

    public Task<Result<int>> HandleAsync(CheckSavedSearchesCommand command, CancellationToken ct)
    {
        Interlocked.Increment(ref _calls);

        return behaviour switch
        {
            Behaviour.ReturnFailure => Task.FromResult(
                Result<int>.Failure(Error.Validation("Test.Failure", "Run failed on purpose."))),
            Behaviour.Throw => throw new InvalidOperationException("Run failed on purpose."),
            Behaviour.ReturnNotified => Task.FromResult<Result<int>>(Notified),
            _ => Task.FromResult<Result<int>>(0)
        };
    }
}
