using System.Reflection;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Aow.Game.Tests;

/// <summary>
/// Names what keeps an object in memory, for a test that finds its weak reference alive: the chain of fields from a
/// static field or from a given root to the object. A local of a running method and a handle are not in the search.
/// </summary>
internal static class HoldingPath
{
    private static readonly Dictionary<Type, FieldInfo[]> s_fields = [];

    /// <summary>Runs the collector until nothing of the last rounds is left for a finalizer.</summary>
    internal static void Collect()
    {
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }

    /// <summary>
    /// One text for each field that holds a target: the shortest chain from a root to it. The search does not go on
    /// through a target, so each text names a place of its own to repair.
    /// </summary>
    internal static List<string> Find(IReadOnlyCollection<object> targets, params ReadOnlySpan<object> roots)
    {
        HashSet<object> wanted = [with(ReferenceEqualityComparer.Instance), .. targets];
        Dictionary<object, (object? Holder, string Field)> holders = [with(ReferenceEqualityComparer.Instance)];
        Dictionary<(Type? Holder, string Field, Type Target), string> ways = [];
        Queue<object> waiting = [];
        foreach (object root in roots)
        {
            Note(root, holder: null, field: "root");
        }

        foreach (FieldInfo field in StaticFields())
        {
            try
            {
                Visit(field.GetValue(null), holder: null, field: $"{field.DeclaringType!.Name}.{field.Name}");
            }
            catch (Exception error) when (error is TargetInvocationException or TypeInitializationException or NotSupportedException or FieldAccessException or InvalidOperationException)
            {
                // The class was never used, so its field holds nothing.
            }
        }

        while (waiting.TryDequeue(out object? holder))
        {
            VisitFields(holder, holder, prefix: "");
        }

        return [.. ways.Values];

        void Note(object value, object? holder, string field)
        {
            if (wanted.Contains(value))
            {
                _ = ways.TryAdd((holder?.GetType(), field, value.GetType()), $"{Describe(holder)}{field}: {value.GetType().Name}");
            }
            else if (holders.TryAdd(value, (holder, field)))
            {
                waiting.Enqueue(value);
            }
        }

        // A structure has no identity of its own, so its fields belong to the object around it.
        void Visit(object? value, object? holder, string field)
        {
            if (value is null or string or Pointer or WeakReference or MemberInfo or Assembly || IsSuspendedMethod(value) || IsWeak(value.GetType()))
            {
                return;
            }

            if (value.GetType().IsValueType)
            {
                VisitFields(value, holder, prefix: $"{field}.");
            }
            else
            {
                Note(value, holder, field);
            }
        }

        void VisitFields(object value, object? holder, string prefix)
        {
            if (value is Array array)
            {
                if (HoldsObjects(array.GetType().GetElementType()!))
                {
                    int index = 0;
                    foreach (object? element in array)
                    {
                        Visit(element, holder, field: $"{prefix}[{index++}]");
                    }
                }

                return;
            }

            foreach (FieldInfo field in Fields(value.GetType()))
            {
                Visit(field.GetValue(value), holder, field: prefix + field.Name);
            }
        }

        string Describe(object? holder)
        {
            string way = "";
            for (object? at = holder; at is not null; at = holders[at].Holder)
            {
                way = $"{holders[at].Field}: {at.GetType().Name} -> {way}";
            }

            return way;
        }
    }

    // The runtime keeps a waiting async method in an object that refuses to tell its type. Its locals are, as those of a
    // running method, not in the search.
    private static bool IsSuspendedMethod(object value)
    {
        try
        {
            _ = value.GetType();
            return false;
        }
        catch (NotSupportedException)
        {
            return true;
        }
    }

    private static IEnumerable<FieldInfo> StaticFields()
        => AppDomain.CurrentDomain.GetAssemblies()
            .Where(static assembly => !assembly.IsDynamic && assembly.GetName().Name is { } name && !name.StartsWith("xunit", comparisonType: StringComparison.OrdinalIgnoreCase))
            .SelectMany(static assembly => assembly.GetTypes())
            .Where(static type => !type.ContainsGenericParameters)
            .SelectMany(static type => type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(static field => !field.IsLiteral && HoldsObjects(field.FieldType));

    private static FieldInfo[] Fields(Type type)
    {
        if (!s_fields.TryGetValue(type, out FieldInfo[]? fields))
        {
            List<FieldInfo> found = [];
            for (Type? declaring = type; declaring is not null; declaring = declaring.BaseType)
            {
                found.AddRange(declaring.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(static field => HoldsObjects(field.FieldType)));
            }

            fields = [.. found];
            s_fields.Add(type, fields);
        }

        return fields;
    }

    private static bool HoldsObjects(Type type)
        => !type.IsPrimitive && !type.IsEnum && !type.IsPointer && !type.IsFunctionPointer && !type.IsByRefLike && type != typeof(string) && type != typeof(decimal);

    private static bool IsWeak(Type type)
        => type == typeof(GCHandle) || type == typeof(DependentHandle) || (type.IsGenericType && type.GetGenericTypeDefinition() is { } definition && (definition == typeof(WeakReference<>) || definition == typeof(ConditionalWeakTable<,>)));
}
