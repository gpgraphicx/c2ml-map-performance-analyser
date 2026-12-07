using System.Reflection;

namespace MapPerformanceAnalyser.Tests;

[AttributeUsage(AttributeTargets.Method)]
public sealed class FactAttribute : Attribute { }

[AttributeUsage(AttributeTargets.Method)]
public sealed class TheoryAttribute : Attribute { }

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class InlineDataAttribute : Attribute
{
    public object?[] Data { get; }
    public InlineDataAttribute(params object?[] data) => Data = data;
}

public sealed class AssertionException : Exception
{
    public AssertionException(string message) : base(message) { }
}

public static class Assert
{
    public static void True(bool condition, string? message = null)
    {
        if (!condition)
            throw new AssertionException(message ?? "Expected condition to be true.");
    }

    public static void False(bool condition, string? message = null)
    {
        if (condition)
            throw new AssertionException(message ?? "Expected condition to be false.");
    }

    public static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new AssertionException($"Expected '{expected}', but got '{actual}'.");
    }

    public static void Equal(double expected, double actual, int precision)
    {
        double tol = Math.Pow(10, -precision);
        if (Math.Abs(expected - actual) > tol)
            throw new AssertionException($"Expected {expected} (±{tol}), but got {actual}.");
    }

    public static void InRange<T>(T actual, T low, T high) where T : IComparable<T>
    {
        if (actual.CompareTo(low) < 0 || actual.CompareTo(high) > 0)
            throw new AssertionException($"Expected {actual} to be in range [{low}, {high}].");
    }

    public static void NotNull(object? value)
    {
        if (value is null)
            throw new AssertionException("Expected value to be non-null.");
    }

    public static void Empty<T>(IEnumerable<T> collection)
    {
        if (collection.Any())
            throw new AssertionException("Expected collection to be empty.");
    }

    public static void Single<T>(IEnumerable<T> collection)
    {
        int count = collection.Count();
        if (count != 1)
            throw new AssertionException($"Expected single item, but found {count}.");
    }

    public static void Contains<T>(IEnumerable<T> collection, Predicate<T> filter)
    {
        if (!collection.Any(item => filter(item)))
            throw new AssertionException("Expected collection to contain a matching item.");
    }

    public static void Contains(string expectedSubstring, string actualString)
    {
        if (actualString == null || !actualString.Contains(expectedSubstring, StringComparison.Ordinal))
            throw new AssertionException($"Expected string to contain '{expectedSubstring}'.");
    }
}

internal static class Program
{
    private static int Main()
    {
        int passed = 0;
        int failed = 0;

        var testTypes = Assembly.GetExecutingAssembly()
            .GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.Name.EndsWith("Tests", StringComparison.Ordinal))
            .OrderBy(t => t.Name);

        foreach (var type in testTypes)
        {
            var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            foreach (var method in methods)
            {
                bool isFact = method.GetCustomAttribute<FactAttribute>() != null;
                var inlineData = method.GetCustomAttributes<InlineDataAttribute>().ToArray();

                if (isFact)
                {
                    RunCase(type, method, null, ref passed, ref failed);
                }
                else if (inlineData.Length > 0)
                {
                    foreach (var data in inlineData)
                        RunCase(type, method, data.Data, ref passed, ref failed);
                }
            }
        }

        Console.WriteLine();
        Console.WriteLine($"Test summary: {passed} passed, {failed} failed ({passed + failed} total).");
        return failed == 0 ? 0 : 1;
    }

    private static void RunCase(Type type, MethodInfo method, object?[]? args, ref int passed, ref int failed)
    {
        string argLabel = args is { Length: > 0 } ? $"({string.Join(", ", args)})" : "";
        string label = $"{type.Name}.{method.Name}{argLabel}";
        try
        {
            object instance = Activator.CreateInstance(type)!;
            method.Invoke(instance, args);
            passed++;
            Console.WriteLine($"  [PASS] {label}");
        }
        catch (TargetInvocationException tie) when (tie.InnerException != null)
        {
            failed++;
            Console.Error.WriteLine($"  [FAIL] {label}: {tie.InnerException.Message}");
        }
        catch (Exception ex)
        {
            failed++;
            Console.Error.WriteLine($"  [FAIL] {label}: {ex.Message}");
        }
    }
}
