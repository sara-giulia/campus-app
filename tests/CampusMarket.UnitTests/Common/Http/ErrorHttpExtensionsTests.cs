using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Domain.Common;
using Microsoft.AspNetCore.Http;

namespace CampusMarket.UnitTests.Common.Http;

public class ErrorHttpExtensionsTests
{
    private const string Code = "Listing.NotFound";
    private const string Message = "Listing '42' was not found.";

    [Theory]
    [InlineData(ErrorType.Validation, StatusCodes.Status400BadRequest)]
    [InlineData(ErrorType.NotFound, StatusCodes.Status404NotFound)]
    [InlineData(ErrorType.Conflict, StatusCodes.Status409Conflict)]
    [InlineData(ErrorType.Forbidden, StatusCodes.Status403Forbidden)]
    [InlineData(ErrorType.Unavailable, StatusCodes.Status503ServiceUnavailable)]
    public void Given_ErrorOfType_When_ConvertingToProblem_Then_StatusFollowsTheType(ErrorType type, int expectedStatus)
    {
        var error = new Error(Code, Message, type);

        var problem = error.ToProblem();

        problem.StatusCode.Should().Be(expectedStatus);
        problem.ProblemDetails.Status.Should().Be(expectedStatus);
    }

    [Fact]
    public void Given_UndefinedErrorType_When_ConvertingToProblem_Then_Returns500()
    {
        var error = new Error(Code, Message, (ErrorType)999);

        var problem = error.ToProblem();

        problem.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        problem.ProblemDetails.Status.Should().Be(StatusCodes.Status500InternalServerError);
    }

    [Fact]
    public void Given_Error_When_ConvertingToProblem_Then_TitleIsTheCodeAndDetailIsTheMessage()
    {
        var error = Error.NotFound(Code, Message);

        var problem = error.ToProblem();

        problem.ProblemDetails.Title.Should().Be(Code);
        problem.ProblemDetails.Detail.Should().Be(Message);
    }

    [Fact]
    public void Given_Error_When_ConvertingToProblem_Then_CodeExtensionIsTheCode()
    {
        var error = Error.Conflict(Code, Message);

        var problem = error.ToProblem();

        problem.ProblemDetails.Extensions.Should().ContainKey("code").WhoseValue.Should().Be(Code);
        problem.ProblemDetails.Extensions.Should().HaveCount(1);
    }

    [Fact]
    public void Given_ExplicitStatusCode_When_ConvertingToProblem_Then_UsesItInsteadOfTheType()
    {
        var error = Error.Validation("Auth.InvalidCredentials", "The email or the password is wrong.");

        var problem = error.ToProblem(StatusCodes.Status401Unauthorized);

        problem.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        problem.ProblemDetails.Status.Should().Be(StatusCodes.Status401Unauthorized);
        problem.ProblemDetails.Title.Should().Be("Auth.InvalidCredentials");
        problem.ProblemDetails.Detail.Should().Be("The email or the password is wrong.");
        problem.ProblemDetails.Extensions.Should().ContainKey("code").WhoseValue.Should().Be("Auth.InvalidCredentials");
    }
}
