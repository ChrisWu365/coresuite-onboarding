using System.Text.RegularExpressions;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Extensions;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnit;
using CoreSuite.Api.Auth;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace CoreSuite.UnitTests;

/// <summary>
/// The module and slice boundaries of the architecture rules (docs/rules/01-backend-dotnet.md), enforced in the
/// build. Every rule asserts that it found types to judge: a rename that empties a rule would otherwise pass
/// silently. ArchUnitNET's <c>Check</c> fails on an empty subject set by default; the imperative rules assert it.
/// </summary>
public class ArchitectureTests
{
    private static readonly Architecture Architecture = new ArchLoader()
        .LoadAssemblies(
            typeof(ConnectController).Assembly,
            typeof(Result).Assembly,
            typeof(CoreSuite.Modules.Hr.DependencyInjection).Assembly,
            typeof(CoreSuite.Modules.Identity.DependencyInjection).Assembly)
        .Build();

    private static readonly Regex ModuleOf = new(@"^CoreSuite\.Modules\.(?<module>[^.]+)(\.|$)", RegexOptions.Compiled);

    // Features.<Area>.<Slice>[.anything]: the namespace of one vertical slice.
    private static readonly Regex SliceOf = new(
        @"^(?<area>CoreSuite\.Modules\.[^.]+\.Features\.[^.]+)\.(?<slice>[^.]+)(\..*)?$", RegexOptions.Compiled);

    // DependencyInjection in the bare module namespace, plus nested closure types ("+<>c").
    private static readonly Regex CompositionRoot = new(
        @"^CoreSuite\.Modules\.[^.]+\.DependencyInjection(\+.*)?$", RegexOptions.Compiled);

    // Domain code: a module namespace outside Features. The Identity module is excluded on purpose: it is built
    // on ASP.NET Core Identity (UserManager, IdentityDbContext), so it depends on Microsoft.AspNetCore.* by design.
    private const string DomainNamespaces =
        @"^CoreSuite\.Modules\.(?!Identity(\.|$))[^.]+(\.(?!Features(\.|$)).+)?$";

    [Fact]
    public void Controllers_do_not_depend_on_a_DbContext()
    {
        // Controllers only route and delegate; data access belongs to the slice handler.
        var controllers = Types().That().AreAssignableTo(typeof(ControllerBase));

        Assert.NotEmpty(controllers.GetObjects(Architecture));
        controllers
            .Should().NotDependOnAnyTypesThat().AreAssignableTo(typeof(DbContext))
            .Check(Architecture);
    }

    [Fact]
    public void A_module_depends_on_another_module_only_through_a_public_Queries_interface()
    {
        // Strict module boundaries: no reaching into another module's types or tables, only IModuleQueries.
        var inModules = Architecture.Types.Where(type => ModuleOf.IsMatch(type.Namespace.FullName)).ToList();
        Assert.NotEmpty(inModules);
        Assert.True(inModules.Select(ModuleName).Distinct().Count() >= 2, "Expected at least two modules.");

        var violations = inModules
            .SelectMany(type => type.Dependencies
                .Where(dependency => IsForeignModule(type, dependency.Target) && !IsPublicQueriesInterface(dependency.Target))
                .Select(dependency => $"{type.FullName} depends on {dependency.Target.FullName}"))
            .Distinct()
            .ToList();

        Assert.True(violations.Count == 0, "Cross-module dependencies:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void The_SharedKernel_does_not_depend_on_modules_or_the_Api()
    {
        // The kernel is the bottom of the dependency graph: everything may use it, it may use nothing above it.
        var kernel = Types().That().ResideInNamespaceMatching(@"^CoreSuite\.SharedKernel(\..*)?$");

        Assert.NotEmpty(kernel.GetObjects(Architecture));
        kernel
            .Should().NotDependOnAnyTypesThat()
            .ResideInNamespaceMatching(@"^CoreSuite\.(Modules|Api)(\..*)?$")
            .Check(Architecture);
    }

    [Fact]
    public void A_slice_handler_is_used_only_by_its_own_slice_and_its_areas_controller()
    {
        // A slice is self-contained. Shared behaviour goes into an area-level query or service, not through
        // another slice's handler, so slices stay independently changeable.
        var handlers = Architecture.Types
            .Where(type => type.Name.EndsWith("Handler", StringComparison.Ordinal) && SliceOf.IsMatch(type.Namespace.FullName))
            .ToList();
        Assert.NotEmpty(handlers);

        var violations = Architecture.Types
            .SelectMany(user => user.Dependencies
                .Where(dependency => handlers.Contains(dependency.Target) && !MayUse(user, dependency.Target))
                .Select(dependency => $"{user.FullName} depends on {dependency.Target.FullName}"))
            .Distinct()
            .ToList();

        Assert.True(violations.Count == 0, "Handlers used outside their slice:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void Domain_code_does_not_depend_on_AspNetCore()
    {
        // The domain model stays free of the web framework so it can be tested and reasoned about without HTTP.
        var domain = Types().That().ResideInNamespaceMatching(DomainNamespaces);

        Assert.NotEmpty(domain.GetObjects(Architecture));
        domain
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceMatching(@"^Microsoft\.AspNetCore(\..*)?$")
            .Check(Architecture);
    }

    private static string ModuleName(IType type) => ModuleOf.Match(type.Namespace.FullName).Groups["module"].Value;

    private static bool IsForeignModule(IType user, IType target)
    {
        var targetModule = ModuleOf.Match(target.Namespace.FullName);
        return targetModule.Success && targetModule.Groups["module"].Value != ModuleName(user);
    }

    private static bool IsPublicQueriesInterface(IType type) =>
        type is Interface && type.Visibility == Visibility.Public && Regex.IsMatch(type.Name, @"^I\w*Queries$");

    private static bool MayUse(IType user, IType handler)
    {
        var slice = SliceOf.Match(handler.Namespace.FullName);
        var sliceNamespace = slice.Groups["area"].Value + "." + slice.Groups["slice"].Value;
        var userNamespace = user.Namespace.FullName;

        var inSlice = userNamespace == sliceNamespace || userNamespace.StartsWith(sliceNamespace + ".", StringComparison.Ordinal);
        var isAreaController = userNamespace == slice.Groups["area"].Value
            && user.IsAssignableTo(typeof(ControllerBase).FullName!);
        // The module's composition root registers every handler. Only that one type is exempt (and its
        // compiler-generated nested types), not the whole bare module namespace with the DbContext and helpers.
        var isCompositionRoot = CompositionRoot.IsMatch(user.FullName);
        return inSlice || isAreaController || isCompositionRoot;
    }
}
