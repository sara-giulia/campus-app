using CampusMarket.Api.Domain.Members;
using CampusMarket.Api.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CampusMarket.IntegrationTests.Infrastructure;

// GetByEmailAsync and IsEmailTakenAsync of EfMemberRepository against PostgreSQL. The members' emails contain
// one another ("ana@..." is the end of "diana@..."), so a match that is not exact shows.
public sealed class MemberEmailLookupRepositoryTests : IntegrationTestBase
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly Member _diana = Member.Create("Diana Ionescu", "diana@student.ro", CreatedAt).Value;
    private readonly Member _ana = Member.Create("Ana Popescu", "  Ana@Student.RO ", CreatedAt.AddHours(1)).Value;

    private static Email EmailOf(string value) => Email.Create(value).Value;

    private Task<bool> IsTakenAsync(string email, Guid? excludedMemberId = null) =>
        QueryDbAsync(db => new EfMemberRepository(db).IsEmailTakenAsync(EmailOf(email), excludedMemberId));

    [Fact]
    public async Task Given_StoredNormalizedEmail_When_GettingByEmail_Then_ReturnsThatMemberNotTracked()
    {
        // Arrange
        await SeedAsync(_diana, _ana);

        // Act
        var (found, tracked) = await QueryDbAsync(async db =>
        {
            var member = await new EfMemberRepository(db).GetByEmailAsync(EmailOf("ana@student.ro"));
            return (member, db.ChangeTracker.Entries().Count());
        });

        // Assert
        found.Should().BeEquivalentTo(_ana);
        tracked.Should().Be(0);

        var stored = await QueryDbAsync(db => db.Database
            .SqlQuery<string>($"""SELECT "Email" AS "Value" FROM "Members" WHERE "Id" = {_ana.Id}""")
            .SingleAsync());
        stored.Should().Be("ana@student.ro");
    }

    [Theory]
    [InlineData("ANA@STUDENT.RO")]
    [InlineData("  ana@student.ro  ")]
    [InlineData("\tAna@Student.Ro ")]
    public async Task Given_DifferentCaseOrSpaces_When_GettingByNormalizedEmail_Then_ReturnsTheMember(string typed)
    {
        // Arrange
        await SeedAsync(_diana, _ana);

        // Act
        var found = await QueryDbAsync(db => new EfMemberRepository(db).GetByEmailAsync(EmailOf(typed)));

        // Assert
        found!.Id.Should().Be(_ana.Id);
    }

    [Theory]
    [InlineData("ion@student.ro")]
    [InlineData("na@student.ro")]
    [InlineData("ana@student.r")]
    [InlineData("%@student.ro")]
    public async Task Given_UnknownEmail_When_GettingByEmail_Then_ReturnsNull(string unknown)
    {
        // Arrange
        await SeedAsync(_diana, _ana);

        // Act
        var found = await QueryDbAsync(db => new EfMemberRepository(db).GetByEmailAsync(EmailOf(unknown)));

        // Assert
        found.Should().BeNull();
    }

    [Theory]
    [InlineData("ana@student.ro", true)]
    [InlineData(" ANA@Student.ro ", true)]
    [InlineData("ion@student.ro", false)]
    [InlineData("na@student.ro", false)]
    public async Task Given_NoExcludedMember_When_CheckingEmail_Then_IsTakenOnlyWhenAMemberHasIt(string email, bool expected)
    {
        // Arrange
        await SeedAsync(_diana, _ana);

        // Act
        var taken = await IsTakenAsync(email);

        // Assert
        taken.Should().Be(expected);
    }

    [Fact]
    public async Task Given_OwnEmail_When_CheckingWithOwnIdExcluded_Then_IsNotTaken()
    {
        // Arrange
        await SeedAsync(_diana, _ana);

        // Act
        var taken = await IsTakenAsync("ana@student.ro", _ana.Id);

        // Assert
        taken.Should().BeFalse();
    }

    [Fact]
    public async Task Given_EmailOfAnotherMember_When_CheckingWithOwnIdExcluded_Then_IsTaken()
    {
        // Arrange
        await SeedAsync(_diana, _ana);

        // Act
        var taken = await IsTakenAsync("diana@student.ro", _ana.Id);

        // Assert
        taken.Should().BeTrue();
    }

    [Fact]
    public async Task Given_FreeEmail_When_CheckingWithOwnIdExcluded_Then_IsNotTaken()
    {
        // Arrange
        await SeedAsync(_diana, _ana);

        // Act
        var taken = await IsTakenAsync("ion@student.ro", _ana.Id);

        // Assert
        taken.Should().BeFalse();
    }
}
