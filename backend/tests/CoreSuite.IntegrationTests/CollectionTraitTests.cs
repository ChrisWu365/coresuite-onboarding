using System.Reflection;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// CI runs the collections on separate runners, selected by the <see cref="ApiCollections.Trait"/> trait (ApiCollections.cs). A test
/// class without that trait, or with one that names another collection, would run in no shard or in the wrong one, silently.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class CollectionTraitTests
{
    private static readonly string[] Collections = [ApiCollections.Onboarding, ApiCollections.Workforce, ApiCollections.Compliance];

    [Fact]
    public void Every_test_class_is_in_one_of_the_three_collections_and_carries_the_matching_trait()
    {
        var testClasses = typeof(CollectionTraitTests).Assembly.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && type.GetMethods().Any(IsTest))
            .ToList();

        var wrong = testClasses.Where(type => !HasMatchingTrait(type)).Select(type => type.Name).ToList();

        Assert.NotEmpty(testClasses);
        Assert.Empty(wrong);
    }

    // [Theory] derives from [Fact], so this finds both.
    private static bool IsTest(MethodInfo method) => method.GetCustomAttributes<FactAttribute>(inherit: true).Any();

    // xUnit's CollectionAttribute and TraitAttribute keep their arguments private, so they are read from the metadata.
    private static bool HasMatchingTrait(Type type)
    {
        var attributes = type.GetCustomAttributesData();
        var collections = Arguments(attributes, typeof(CollectionAttribute)).Select(arguments => arguments[0]).ToList();
        var traits = Arguments(attributes, typeof(TraitAttribute)).Where(arguments => arguments[0] == ApiCollections.Trait).ToList();
        return collections is [var name]
            && Collections.Contains(name)
            && traits is [[_, var value]]
            && value == name;
    }

    private static IEnumerable<string?[]> Arguments(IList<CustomAttributeData> attributes, Type attributeType) =>
        attributes
            .Where(attribute => attribute.AttributeType == attributeType)
            .Select(attribute => attribute.ConstructorArguments.Select(argument => argument.Value as string).ToArray());
}
