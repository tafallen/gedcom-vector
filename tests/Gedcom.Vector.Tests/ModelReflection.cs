using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Gedcom.Vector.Model;

namespace Gedcom.Vector.Tests;

/// <summary>Helpers for tests that walk the typed model by reflection, so that a member added to it is not missed.</summary>
internal static class ModelReflection
{
    /// <summary>Builds a document with one object at each step of the path, and returns it with the last object.</summary>
    public static (GedcomDocument Document, object Owner) Build(List<PropertyInfo> path)
    {
        var document = new GedcomDocument();
        object owner = document;
        foreach (var step in path)
        {
            var value = Create(ElementType(step));
            if (IsList(step.PropertyType))
            {
                ((IList)step.GetValue(owner)!).Add(value);
            }
            else
            {
                step.SetValue(owner, value);
            }

            owner = value;
        }

        return (document, owner);
    }

    /// <summary>Gets the type of the property or, for a list, of its items.</summary>
    public static Type ElementType(PropertyInfo property) =>
        IsList(property.PropertyType) ? property.PropertyType.GetGenericArguments()[0] : property.PropertyType;

    /// <summary>Whether to walk into the type. An extension and its structure are not: they have tests of their own.</summary>
    public static bool IsModelClass(Type type) =>
        type.IsClass && type.Namespace == typeof(GedcomDocument).Namespace
        && type != typeof(GedcomExtension) && type != typeof(GedcomStructure);

    private static bool IsList(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>);

    private static object Create(Type type)
    {
        var value = type.GetConstructor(Type.EmptyTypes) is null
            ? RuntimeHelpers.GetUninitializedObject(type)
            : Activator.CreateInstance(type)!;
        if (value is ExtensionRecord record)
        {
            record.Structure = new GedcomStructure();
        }

        return value;
    }
}
