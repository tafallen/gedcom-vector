using System.Reflection;
using Gedcom.Vector.Model;
using Xunit;

namespace Gedcom.Vector.Tests.Model;

public class LazyListAccessorTests
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void EveryLazyListHasAnOrNullAccessor()
    {
        var failures = new List<string>();
        var checkedLists = 0;

        var types = typeof(GedcomDocument).Assembly.GetTypes()
            .Where(t => t.Namespace is { } ns && ns.StartsWith("Gedcom.Vector.Model", StringComparison.Ordinal))
            .Where(t => t is { IsClass: true, IsAbstract: false } && !t.IsNested && t.GetConstructor(Instance, Type.EmptyTypes) is not null);

        foreach (var type in types)
        {
            foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (!IsLazyList(property, out var field))
                {
                    continue;
                }

                checkedLists++;
                var label = $"{type.Name}.{property.Name}";
                var accessor = property.DeclaringType!.GetProperty(property.Name + "OrNull", Instance);
                if (accessor is null || accessor.GetMethod is not { IsAssembly: true } || accessor.PropertyType != property.PropertyType)
                {
                    failures.Add($"{label}: missing internal {property.Name}OrNull");
                    continue;
                }

                var instance = Activator.CreateInstance(type, nonPublic: true)!;
                if (accessor.GetValue(instance) is not null || field.GetValue(instance) is not null)
                {
                    failures.Add($"{label}: not null on a new instance");
                    continue;
                }

                var list = property.GetValue(instance);
                if (!ReferenceEquals(list, accessor.GetValue(instance)))
                {
                    failures.Add($"{label}: does not return the created list");
                }
            }
        }

        Assert.True(checkedLists > 80, $"only {checkedLists} lazy lists found");
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private static bool IsLazyList(PropertyInfo property, out FieldInfo field)
    {
        field = null!;
        if (property.SetMethod is not null || property.GetIndexParameters().Length != 0 || !IsList(property.PropertyType))
        {
            return false;
        }

        var name = "_" + char.ToLowerInvariant(property.Name[0]) + property.Name[1..];
        var found = property.DeclaringType!.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (found is null || !IsList(found.FieldType))
        {
            return false;
        }

        field = found;
        return true;
    }

    private static bool IsList(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>);
}
