using CampusMarket.Api.Domain.Common;

namespace CampusMarket.UnitTests.Domain.Common;

public class UnitOfWorkTests
{
    // Implements only CommitAsync, so ExecuteInTransactionAsync is the default of the interface.
    private sealed class CommitOnlyUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> CommitAsync(CancellationToken ct)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }

    [Fact]
    public async Task Given_ImplementationWithoutTransactions_When_ExecutingInTransaction_Then_RunsTheWorkOnce()
    {
        var unitOfWork = new CommitOnlyUnitOfWork();
        IUnitOfWork asInterface = unitOfWork;

        await asInterface.ExecuteInTransactionAsync(async () =>
        {
            await unitOfWork.CommitAsync(CancellationToken.None);
            await unitOfWork.CommitAsync(CancellationToken.None);
        }, CancellationToken.None);

        unitOfWork.SaveCount.Should().Be(2);
    }
}
