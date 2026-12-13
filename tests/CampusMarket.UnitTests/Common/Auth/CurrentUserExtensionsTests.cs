using System.Security.Claims;
using CampusMarket.Api.Common.Auth;

namespace CampusMarket.UnitTests.Common.Auth;

public class CurrentUserExtensionsTests
{
    [Fact]
    public void Given_SubClaim_When_GettingMemberId_Then_ReturnsThatGuid()
    {
        var memberId = new Guid("11111111-1111-1111-1111-111111111111");
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", memberId.ToString())], "test"));

        var result = user.GetMemberId();

        result.Should().Be(memberId);
    }

    [Fact]
    public void Given_AdminRoleClaim_When_CheckingIsAdmin_Then_ReturnsTrue()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("role", "Admin")], "test"));

        var result = user.IsAdmin();

        result.Should().BeTrue();
    }

    [Fact]
    public void Given_StudentRoleClaim_When_CheckingIsAdmin_Then_ReturnsFalse()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("role", "Student")], "test"));

        var result = user.IsAdmin();

        result.Should().BeFalse();
    }

    [Fact]
    public void Given_NoRoleClaim_When_CheckingIsAdmin_Then_ReturnsFalse()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "11111111-1111-1111-1111-111111111111")], "test"));

        var result = user.IsAdmin();

        result.Should().BeFalse();
    }

    [Fact]
    public void Given_SubAndAdminRole_When_AsCurrentMember_Then_ReturnsBoth()
    {
        var memberId = new Guid("22222222-2222-2222-2222-222222222222");
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", memberId.ToString()), new Claim("role", "Admin")], "test"));

        var current = user.AsCurrentMember();

        current.Should().Be(new CurrentMember(memberId, true));
    }

    [Fact]
    public void Given_SubOnly_When_AsCurrentMember_Then_IsAdminIsFalse()
    {
        var memberId = new Guid("33333333-3333-3333-3333-333333333333");
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", memberId.ToString())], "test"));

        var current = user.AsCurrentMember();

        current.Should().Be(new CurrentMember(memberId, false));
    }

    [Fact]
    public void Given_ValidSub_When_GetMemberIdOrNull_Then_ReturnsThatGuid()
    {
        var memberId = new Guid("44444444-4444-4444-4444-444444444444");
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", memberId.ToString())], "test"));

        var result = user.GetMemberIdOrNull();

        result.Should().Be(memberId);
    }

    [Fact]
    public void Given_NoSub_When_GetMemberIdOrNull_Then_ReturnsNull()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity());

        var result = user.GetMemberIdOrNull();

        result.Should().BeNull();
    }
}
