using CampusMarket.Api.Common.Http;
using CampusMarket.Api.Common.Validation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CampusMarket.UnitTests.Common.Http;

public class ValidationFilterTests
{
    private static readonly string[] BodyMessage = ["Request body is missing or invalid."];
    private static readonly string[] TitleMessages = ["Title is required."];
    private static readonly string[] PriceMessages = ["Price must be positive.", "Price is too high."];

    private sealed class TestRequest(Dictionary<string, string[]> errors) : IValidatable
    {
        public int ValidateCount { get; private set; }

        public Dictionary<string, string[]> Validate()
        {
            ValidateCount++;
            return errors;
        }
    }

    private sealed class RecordingNext
    {
        public object Result { get; } = new();
        public int CallCount { get; private set; }

        public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context)
        {
            CallCount++;
            return ValueTask.FromResult<object?>(Result);
        }
    }

    private static DefaultEndpointFilterInvocationContext BuildContext(params object?[] arguments) =>
        new DefaultEndpointFilterInvocationContext(new DefaultHttpContext(), arguments);

    [Fact]
    public async Task Given_NoRequestArgument_When_Filtering_Then_ReturnsBodyValidationProblemAndDoesNotCallNext()
    {
        var filter = new ValidationFilter<TestRequest>();
        var next = new RecordingNext();
        var context = BuildContext("not a request", 42);

        var result = await filter.InvokeAsync(context, next.InvokeAsync);

        var problem = result.Should().BeOfType<ValidationProblem>().Subject;
        problem.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        problem.ProblemDetails.Errors.Should().ContainSingle();
        problem.ProblemDetails.Errors["body"].Should().Equal(BodyMessage);
        next.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_InvalidRequest_When_Filtering_Then_ReturnsValidationProblemWithErrorsAndDoesNotCallNext()
    {
        var filter = new ValidationFilter<TestRequest>();
        var next = new RecordingNext();
        var request = new TestRequest(new Dictionary<string, string[]>
        {
            ["title"] = TitleMessages,
            ["price"] = PriceMessages
        });
        var context = BuildContext(request);

        var result = await filter.InvokeAsync(context, next.InvokeAsync);

        var problem = result.Should().BeOfType<ValidationProblem>().Subject;
        problem.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        problem.ProblemDetails.Errors.Should().HaveCount(2);
        problem.ProblemDetails.Errors["title"].Should().Equal(TitleMessages);
        problem.ProblemDetails.Errors["price"].Should().Equal(PriceMessages);
        request.ValidateCount.Should().Be(1);
        next.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_ValidRequest_When_Filtering_Then_CallsNextOnceAndReturnsItsResult()
    {
        var filter = new ValidationFilter<TestRequest>();
        var next = new RecordingNext();
        var request = new TestRequest(new Dictionary<string, string[]>());
        var context = BuildContext(request);

        var result = await filter.InvokeAsync(context, next.InvokeAsync);

        result.Should().BeSameAs(next.Result);
        next.CallCount.Should().Be(1);
        request.ValidateCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_RequestAfterOtherArguments_When_Filtering_Then_ValidatesThatRequest()
    {
        var filter = new ValidationFilter<TestRequest>();
        var next = new RecordingNext();
        var request = new TestRequest(new Dictionary<string, string[]> { ["title"] = TitleMessages });
        var context = BuildContext(Guid.Empty, null, request);

        var result = await filter.InvokeAsync(context, next.InvokeAsync);

        var problem = result.Should().BeOfType<ValidationProblem>().Subject;
        problem.ProblemDetails.Errors["title"].Should().Equal(TitleMessages);
        next.CallCount.Should().Be(0);
    }
}
