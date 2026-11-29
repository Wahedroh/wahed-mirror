// Dependency-free test runner (NuGet/xUnit is not available in every build environment).
// Run: dotnet run --project tests/WahedMirror.Core.Tests   → exit code 0 = all passed.
using System.Collections;
using System.Reflection;

namespace WahedMirror.Core.Tests;

[AttributeUsage(AttributeTargets.Method)]
public sealed class TestAttribute : Attribute { }

public sealed class AssertFailed(string message) : Exception(message);

public static class Check
{
    public static void Equal<T>(T expected, T actual)
    {
        bool same = expected is IEnumerable e && actual is IEnumerable a && expected is not string
            ? e.Cast<object?>().SequenceEqual(a.Cast<object?>())
            : Equals(expected, actual);
        if (!same) throw new AssertFailed($"expected <{Show(expected)}> but got <{Show(actual)}>");
    }

    public static void True(bool condition, string what)
    {
        if (!condition) throw new AssertFailed(what);
    }

    static string Show(object? o) => o is IEnumerable e && o is not string
        ? "[" + string.Join(", ", e.Cast<object?>().Select(x => $"\"{x}\"")) + "]"
        : $"{o}";
}

public static class Program
{
    public static int Main()
    {
        int pass = 0, fail = 0;
        var tests = typeof(Program).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(m => m.GetCustomAttribute<TestAttribute>() is not null)
            .OrderBy(m => m.DeclaringType!.Name).ThenBy(m => m.Name);
        foreach (var m in tests)
        {
            string name = $"{m.DeclaringType!.Name}.{m.Name}";
            try { m.Invoke(null, null); pass++; Console.WriteLine($"PASS {name}"); }
            catch (TargetInvocationException ex)
            {
                fail++;
                Console.WriteLine($"FAIL {name}: {ex.InnerException?.Message}");
            }
        }
        Console.WriteLine($"{pass} passed, {fail} failed");
        return fail == 0 && pass > 0 ? 0 : 1;
    }
}
