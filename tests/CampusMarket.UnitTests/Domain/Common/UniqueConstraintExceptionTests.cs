using CampusMarket.Api.Domain.Common;

namespace CampusMarket.UnitTests.Domain.Common;

public class UniqueConstraintExceptionTests
{
    [Fact]
    public void Given_ConstraintName_When_Creating_Then_KeepsTheNameTheInnerExceptionAndNamesItInTheMessage()
    {
        var inner = new InvalidOperationException("duplicate key");

        var exception = new UniqueConstraintException("IX_RetrainingRuns_OneOpen", inner);

        exception.ConstraintName.Should().Be("IX_RetrainingRuns_OneOpen");
        exception.InnerException.Should().BeSameAs(inner);
        exception.Message.Should().Be("A unique constraint was violated (IX_RetrainingRuns_OneOpen).");
    }

    [Fact]
    public void Given_NoConstraintName_When_Creating_Then_TheMessageSaysUnknown()
    {
        var inner = new InvalidOperationException("duplicate key");

        var exception = new UniqueConstraintException(null, inner);

        exception.ConstraintName.Should().BeNull();
        exception.Message.Should().Be("A unique constraint was violated (unknown).");
    }
}
