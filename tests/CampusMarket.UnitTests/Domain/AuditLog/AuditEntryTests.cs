using CampusMarket.Api.Domain.AuditLog;
using CampusMarket.Api.Domain.Common;

namespace CampusMarket.UnitTests.Domain.AuditLog;

public class AuditEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid AdminId = new("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private const string TargetId = "11111111-1111-1111-1111-111111111111";

    [Fact]
    public void Given_ValidAdminEntry_When_Creating_Then_ReturnsEntryWithEveryField()
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.MemberSuspended,
            AuditTargetType.Member, TargetId, "reportsConfirmed=2"));

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().NotBeEmpty();
        result.Value.OccurredAt.Should().Be(Now);
        result.Value.ActorId.Should().Be(AdminId);
        result.Value.ActorRole.Should().Be(AuditActorRole.Admin);
        result.Value.Action.Should().Be(AuditAction.MemberSuspended);
        result.Value.TargetType.Should().Be(AuditTargetType.Member);
        result.Value.TargetId.Should().Be(TargetId);
        result.Value.Details.Should().Be("reportsConfirmed=2");
    }

    [Fact]
    public void Given_MemberEntry_When_Creating_Then_ReturnsMemberRole()
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Member, AuditAction.PasswordChanged, AuditTargetType.Member, TargetId));

        result.IsSuccess.Should().BeTrue();
        result.Value.ActorRole.Should().Be(AuditActorRole.Member);
    }

    [Fact]
    public void Given_SystemEntryWithoutActor_When_Creating_Then_ReturnsEntryWithNullActor()
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, null, AuditActorRole.System, AuditAction.PaymentSucceeded, AuditTargetType.Payment, TargetId));

        result.IsSuccess.Should().BeTrue();
        result.Value.ActorId.Should().BeNull();
        result.Value.ActorRole.Should().Be(AuditActorRole.System);
    }

    [Fact]
    public void Given_NoDetails_When_Creating_Then_DetailsIsNull()
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId));

        result.IsSuccess.Should().BeTrue();
        result.Value.Details.Should().BeNull();
    }

    [Fact]
    public void Given_TimeWithOffset_When_Creating_Then_StoresItInUtc()
    {
        var local = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(2));

        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            local, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId));

        result.IsSuccess.Should().BeTrue();
        result.Value.OccurredAt.Should().Be(Now);
        result.Value.OccurredAt.Offset.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void Given_TargetIdWithSpaces_When_Creating_Then_StoresItTrimmed()
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.CategoryUpdated, AuditTargetType.Category, "  Textbook  "));

        result.IsSuccess.Should().BeTrue();
        result.Value.TargetId.Should().Be("Textbook");
    }

    [Fact]
    public void Given_TwoEntries_When_Creating_Then_IdsAreDifferent()
    {
        var first = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId));
        var second = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId));

        first.Value.Id.Should().NotBe(second.Value.Id);
    }

    [Fact]
    public void Given_UndefinedActorRole_When_Creating_Then_ReturnsActorRoleInvalid()
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, (AuditActorRole)99, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditEntry.ActorRoleInvalid");
        result.Error.Message.Should().Be("The actor role is not valid.");
    }

    [Fact]
    public void Given_UndefinedAction_When_Creating_Then_ReturnsActionInvalid()
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, (AuditAction)99, AuditTargetType.Listing, TargetId));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditEntry.ActionInvalid");
        result.Error.Message.Should().Be("The action is not valid.");
    }

    [Fact]
    public void Given_UndefinedTargetType_When_Creating_Then_ReturnsTargetTypeInvalid()
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, (AuditTargetType)99, TargetId));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditEntry.TargetTypeInvalid");
        result.Error.Message.Should().Be("The target type is not valid.");
    }

    [Fact]
    public void Given_SystemEntryWithActor_When_Creating_Then_ReturnsSystemWithActor()
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.System, AuditAction.PaymentFailed, AuditTargetType.Payment, TargetId));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditEntry.SystemWithActor");
        result.Error.Message.Should().Be("A System entry must not have an actor id.");
    }

    [Theory]
    [InlineData(AuditActorRole.Admin)]
    [InlineData(AuditActorRole.Member)]
    public void Given_NullActorForSignedInRole_When_Creating_Then_ReturnsActorEmpty(AuditActorRole role)
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, null, role, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditEntry.ActorEmpty");
        result.Error.Message.Should().Be("The actor id must not be empty.");
    }

    [Theory]
    [InlineData(AuditActorRole.Admin)]
    [InlineData(AuditActorRole.Member)]
    public void Given_EmptyActorForSignedInRole_When_Creating_Then_ReturnsActorEmpty(AuditActorRole role)
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, Guid.Empty, role, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditEntry.ActorEmpty");
        result.Error.Message.Should().Be("The actor id must not be empty.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyTargetId_When_Creating_Then_ReturnsTargetEmpty(string? targetId)
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, targetId));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditEntry.TargetEmpty");
        result.Error.Message.Should().Be("The target id must not be empty.");
    }

    [Fact]
    public void Given_TargetIdOfMaxLength_When_Creating_Then_Succeeds()
    {
        var targetId = new string('a', AuditEntry.MaxTargetIdLength);

        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, targetId));

        result.IsSuccess.Should().BeTrue();
        result.Value.TargetId.Should().Be(targetId);
    }

    [Fact]
    public void Given_TargetIdOfMaxLengthWithSpacesAround_When_Creating_Then_Succeeds()
    {
        var targetId = new string('a', AuditEntry.MaxTargetIdLength);

        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, $"  {targetId}  "));

        result.IsSuccess.Should().BeTrue();
        result.Value.TargetId.Should().Be(targetId);
    }

    [Fact]
    public void Given_TargetIdLongerThanMax_When_Creating_Then_ReturnsTargetTooLong()
    {
        var targetId = new string('a', AuditEntry.MaxTargetIdLength + 1);

        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, targetId));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("AuditEntry.TargetTooLong");
        result.Error.Message.Should().Be($"The target id must have at most {AuditEntry.MaxTargetIdLength} characters.");
    }

    [Fact]
    public void Given_UndefinedActionAndEmptyTarget_When_Creating_Then_ReturnsActionInvalid()
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, (AuditAction)99, AuditTargetType.Listing, ""));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("AuditEntry.ActionInvalid");
    }

    [Fact]
    public void Given_EmptyActorAndEmptyTarget_When_Creating_Then_ReturnsActorEmpty()
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, Guid.Empty, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, ""));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("AuditEntry.ActorEmpty");
    }

    [Fact]
    public void Given_DetailsWithSpaces_When_Creating_Then_StoresThemTrimmed()
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId,
            "  reportsConfirmed=1  "));

        result.IsSuccess.Should().BeTrue();
        result.Value.Details.Should().Be("reportsConfirmed=1");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_BlankDetails_When_Creating_Then_DetailsIsNull(string details)
    {
        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId, details));

        result.IsSuccess.Should().BeTrue();
        result.Value.Details.Should().BeNull();
    }

    [Fact]
    public void Given_DetailsOfMaxLength_When_Creating_Then_KeepsThemWhole()
    {
        var details = new string('d', AuditEntry.MaxDetailsLength);

        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId, details));

        result.IsSuccess.Should().BeTrue();
        result.Value.Details.Should().Be(details);
    }

    [Fact]
    public void Given_DetailsLongerThanMax_When_Creating_Then_CutsThemToMaxLength()
    {
        var details = new string('d', AuditEntry.MaxDetailsLength) + "xyz";

        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId, details));

        result.IsSuccess.Should().BeTrue();
        result.Value.Details.Should().Be(new string('d', AuditEntry.MaxDetailsLength));
    }

    [Fact]
    public void Given_LongDetailsWithSpacesAround_When_Creating_Then_TrimsBeforeCutting()
    {
        var details = "   " + new string('d', AuditEntry.MaxDetailsLength) + "   ";

        var result = AuditEntry.Create(new AuditEntry.NewAuditEntry(
            Now, AdminId, AuditActorRole.Admin, AuditAction.ListingHidden, AuditTargetType.Listing, TargetId, details));

        result.IsSuccess.Should().BeTrue();
        result.Value.Details.Should().Be(new string('d', AuditEntry.MaxDetailsLength));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_NullOrBlankText_When_Shortening_Then_ReturnsNull(string? text)
    {
        var shortened = AuditEntry.Shorten(text, 10);

        shortened.Should().BeNull();
    }

    [Fact]
    public void Given_ShortTextWithSpaces_When_Shortening_Then_ReturnsItTrimmed()
    {
        var shortened = AuditEntry.Shorten("  Spam  ", 10);

        shortened.Should().Be("Spam");
    }

    [Fact]
    public void Given_TextOfExactlyMaxLength_When_Shortening_Then_ReturnsItWhole()
    {
        var shortened = AuditEntry.Shorten("abcde", 5);

        shortened.Should().Be("abcde");
    }

    [Fact]
    public void Given_TextOneLongerThanMax_When_Shortening_Then_CutsTheLastCharacter()
    {
        var shortened = AuditEntry.Shorten("abcdef", 5);

        shortened.Should().Be("abcde");
    }

    [Fact]
    public void Given_SuspensionReasonLongerThan500_When_Shortening_Then_KeepsTheFirst500Characters()
    {
        var reason = new string('r', 500) + "tail";

        var shortened = AuditEntry.Shorten(reason, 500);

        shortened.Should().Be(new string('r', 500));
    }
}
