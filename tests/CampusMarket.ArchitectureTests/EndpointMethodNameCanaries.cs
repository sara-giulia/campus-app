namespace CampusMarket.ArchitectureTests.EndpointMethodNameCanaries;

// Canaries for EndpointMethodNameTests. They live in the test assembly, so they never count against the API rules.

// Breaks "no method named Handle". Its HandleAsync follows the naming rule, so the async rule accepts it.
internal static class HandleCanaryEndpoint
{
    public static int Handle() => 0;

    public static Task<int> HandleAsync() => Task.FromResult(0);
}

// Breaks "async methods end with Async": Process returns a Task.
internal static class MissingAsyncSuffixCanaryEndpoint
{
    public static Task<int> Process() => Task.FromResult(0);
}
