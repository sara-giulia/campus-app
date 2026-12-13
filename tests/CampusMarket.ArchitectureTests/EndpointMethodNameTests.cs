using System.Reflection;
using System.Runtime.CompilerServices;
using CampusMarket.Api.Features.Members.StreamMyEvents;
using CampusMarket.Api.Infrastructure.Observability;

namespace CampusMarket.ArchitectureTests;

// Code review rule N-CS-13: an endpoint's async handler method is named HandleAsync, never Handle.
// NetArchTest checks types and their dependencies, not method names, so these rules use plain reflection.
//
// Selection: the top-level classes in CampusMarket.Api.Features whose name ends with "Endpoint". The methods
// checked are the ones declared on the class itself (any visibility, static or instance), without
// compiler-generated ones (lambdas, local functions, async state machines) and without property accessors.
// A method is async when it returns Task, Task<T>, ValueTask or ValueTask<T>.
//
// Synchronous exceptions that exist today, kept explicit instead of weakening the rule:
// - StreamMyEventsEndpoint.Handle returns ServerSentEventsResult<LiveEvent> synchronously (the stream itself
//   is the IAsyncEnumerable inside the result), so "Async" would be a wrong name. It is listed in
//   SyncHandleExceptions; a separate test checks that the entry still exists and is still synchronous, so the
//   exception cannot silently cover an async Handle later or outlive the method.
// - MetricsRouteExtensions.Handle (Ok<MetricsSnapshot>, synchronous) lives in
//   CampusMarket.Api.Infrastructure.Observability and its name does not end with "Endpoint", so the selection
//   never sees it. A test pins both facts: if it moves into Features or becomes async, that test fails and the
//   exception has to be decided again.
//
// The canary tests run the same rules on the canary classes of this test assembly (namespace
// CampusMarket.ArchitectureTests.EndpointMethodNameCanaries), to prove that the rules find a violation.
public class EndpointMethodNameTests : ArchitectureTestBase
{
    private const string FeaturesNamespace = "CampusMarket.Api.Features";
    private const string CanaryNamespace = "CampusMarket.ArchitectureTests.EndpointMethodNameCanaries";

    private static readonly Assembly TestAssembly = typeof(EndpointMethodNameTests).Assembly;

    private static readonly (Type Type, string Method)[] SyncHandleExceptions =
    [
        (typeof(StreamMyEventsEndpoint), "Handle"),
    ];

    private static Type[] EndpointClasses(Assembly assembly, string namespacePrefix) =>
        assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsNested: false }
                && type.Name.EndsWith("Endpoint", StringComparison.Ordinal)
                && (type.Namespace ?? "").StartsWith(namespacePrefix, StringComparison.Ordinal))
            .ToArray();

    private static IEnumerable<MethodInfo> DeclaredMethods(Type type) =>
        type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic
                | BindingFlags.Static | BindingFlags.Instance)
            .Where(method => !method.IsSpecialName
                && !method.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false)
                && !method.Name.Contains('<', StringComparison.Ordinal));

    private static bool IsAsync(MethodInfo method)
    {
        var returnType = method.ReturnType;
        var definition = returnType.IsGenericType ? returnType.GetGenericTypeDefinition() : returnType;
        return definition == typeof(Task) || definition == typeof(Task<>)
            || definition == typeof(ValueTask) || definition == typeof(ValueTask<>);
    }

    private static string Describe(MethodInfo method) => $"{method.DeclaringType!.FullName}.{method.Name}";

    private static string[] MethodsNamedHandle(
        IEnumerable<Type> endpoints, IReadOnlyCollection<(Type Type, string Method)> exceptions) =>
        endpoints
            .SelectMany(DeclaredMethods)
            .Where(method => method.Name == "Handle"
                && !exceptions.Contains((method.DeclaringType!, method.Name)))
            .Select(Describe)
            .Distinct()
            .ToArray();

    private static string[] AsyncMethodsWithoutAsyncSuffix(IEnumerable<Type> endpoints) =>
        endpoints
            .SelectMany(DeclaredMethods)
            .Where(method => IsAsync(method) && !method.Name.EndsWith("Async", StringComparison.Ordinal))
            .Select(Describe)
            .Distinct()
            .ToArray();

    [Fact]
    public void Given_EndpointClasses_When_CheckingMethodNames_Then_HaveNoMethodNamedHandle()
    {
        var endpoints = EndpointClasses(ApiAssembly, FeaturesNamespace);

        endpoints.Should().NotBeEmpty(
            "CampusMarket.Api.Features must contain at least one class whose name ends with 'Endpoint'");

        var violations = MethodsNamedHandle(endpoints, SyncHandleExceptions);

        violations.Should().BeEmpty(
            "endpoint methods are named HandleAsync (N-CS-13); these are named Handle: {0}",
            string.Join(", ", violations));
    }

    [Fact]
    public void Given_EndpointClasses_When_CheckingAsyncMethods_Then_NamesEndWithAsync()
    {
        var endpoints = EndpointClasses(ApiAssembly, FeaturesNamespace);

        endpoints.SelectMany(DeclaredMethods).Where(IsAsync).Should().NotBeEmpty(
            "the endpoint classes must contain at least one async method for this rule to be meaningful");

        var violations = AsyncMethodsWithoutAsyncSuffix(endpoints);

        violations.Should().BeEmpty(
            "async endpoint methods end with 'Async' (N-CS-13); these do not: {0}",
            string.Join(", ", violations));
    }

    [Fact]
    public void Given_SyncHandleExceptions_When_CheckingTheMethods_Then_StillExistAndAreSynchronous()
    {
        var endpoints = EndpointClasses(ApiAssembly, FeaturesNamespace);

        var staleOrAsync = SyncHandleExceptions
            .Where(exception => !endpoints.Contains(exception.Type)
                || !DeclaredMethods(exception.Type).Any(method => method.Name == exception.Method)
                || DeclaredMethods(exception.Type).Any(method => method.Name == exception.Method && IsAsync(method)))
            .Select(exception => $"{exception.Type.FullName}.{exception.Method}")
            .ToArray();

        staleOrAsync.Should().BeEmpty(
            "every exception must name a synchronous Handle of a selected endpoint class (remove the entry or "
            + "rename the method to HandleAsync); these do not: {0}",
            string.Join(", ", staleOrAsync));
    }

    [Fact]
    public void Given_MetricsRouteExtensions_When_SelectingEndpointClasses_Then_IsOutsideTheRuleAndSynchronous()
    {
        var metrics = typeof(MetricsRouteExtensions);

        EndpointClasses(ApiAssembly, FeaturesNamespace).Should().NotContain(metrics,
            "MetricsRouteExtensions is in Infrastructure and its name does not end with 'Endpoint'");
        DeclaredMethods(metrics).Where(method => method.Name == "Handle").Should().ContainSingle()
            .Which.Should().Match<MethodInfo>(method => !IsAsync(method),
                "its Handle is synchronous; if it becomes async it must be renamed HandleAsync");
    }

    [Fact]
    public void Given_CanaryEndpointWithHandle_When_CheckingMethodNames_Then_RuleReportsIt()
    {
        var canaries = EndpointClasses(TestAssembly, CanaryNamespace);

        canaries.Should().HaveCount(2, "the selection must find both canary endpoint classes");

        var violations = MethodsNamedHandle(canaries, []);

        violations.Should().Equal(
            $"{typeof(EndpointMethodNameCanaries.HandleCanaryEndpoint).FullName}.Handle");
    }

    [Fact]
    public void Given_CanaryEndpointWithHandleListedAsException_When_CheckingMethodNames_Then_RuleAcceptsIt()
    {
        var canaries = EndpointClasses(TestAssembly, CanaryNamespace);

        var violations = MethodsNamedHandle(
            canaries, [(typeof(EndpointMethodNameCanaries.HandleCanaryEndpoint), "Handle")]);

        violations.Should().BeEmpty("an explicit exception covers only the method it names");
    }

    [Fact]
    public void Given_CanaryEndpointWithAsyncMethodWithoutSuffix_When_CheckingAsyncMethods_Then_RuleReportsIt()
    {
        var canaries = EndpointClasses(TestAssembly, CanaryNamespace);

        canaries.Should().HaveCount(2, "the selection must find both canary endpoint classes");

        var violations = AsyncMethodsWithoutAsyncSuffix(canaries);

        violations.Should().Equal(
            $"{typeof(EndpointMethodNameCanaries.MissingAsyncSuffixCanaryEndpoint).FullName}.Process");
    }
}
