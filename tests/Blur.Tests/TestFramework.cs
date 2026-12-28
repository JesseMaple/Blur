using System.Text;

namespace Blur.Tests;

public sealed class TestFailureException : Exception
{
    public TestFailureException(string message)
        : base(message)
    {
    }
}

/// <summary>不依赖第三方框架的轻量断言工具。</summary>
public static class Assert
{
    public static void True(bool condition, string? message = null)
    {
        if (!condition)
        {
            throw new TestFailureException(message ?? "期望条件为真，但实际为假");
        }
    }

    public static void False(bool condition, string? message = null) => True(!condition, message ?? "期望条件为假，但实际为真");

    public static void Equal<T>(T expected, T actual, string? message = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new TestFailureException($"{message ?? "值不相等"}；期望：{expected}，实际：{actual}");
        }
    }

    public static void NotEqual<T>(T unexpected, T actual, string? message = null)
    {
        if (EqualityComparer<T>.Default.Equals(unexpected, actual))
        {
            throw new TestFailureException($"{message ?? "值不应相等"}；实际：{actual}");
        }
    }

    public static void NotNull(object? value, string? message = null) =>
        True(value is not null, message ?? "期望对象不为 null");

    public static void Null(object? value, string? message = null) =>
        True(value is null, message ?? "期望对象为 null");

    public static T Single<T>(IEnumerable<T> values, string? message = null)
    {
        List<T> list = values.ToList();
        if (list.Count != 1)
        {
            throw new TestFailureException($"{message ?? "期望序列恰好包含一个元素"}；实际数量：{list.Count}");
        }

        return list[0];
    }

    public static void Contains(string expectedPart, string actual, string? message = null)
    {
        if (!actual.Contains(expectedPart, StringComparison.Ordinal))
        {
            throw new TestFailureException($"{message ?? "文本不包含期望片段"}；期望片段：{expectedPart}，实际：{actual}");
        }
    }

    public static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string? message = null)
    {
        List<T> expectedList = expected.ToList();
        List<T> actualList = actual.ToList();
        if (!expectedList.SequenceEqual(actualList))
        {
            throw new TestFailureException(
                $"{message ?? "序列不相等"}；期望：[{string.Join(", ", expectedList)}]，实际：[{string.Join(", ", actualList)}]");
        }
    }

    public static T Throws<T>(Action action, string? message = null)
        where T : Exception
    {
        try
        {
            action();
        }
        catch (T exception)
        {
            return exception;
        }
        catch (Exception exception)
        {
            throw new TestFailureException($"{message ?? "异常类型不符"}；期望：{typeof(T).Name}，实际：{exception.GetType().Name}");
        }

        throw new TestFailureException(message ?? $"期望抛出 {typeof(T).Name}，但未抛出异常");
    }
}

/// <summary>收集并执行测试用例，输出中文过程与最终统计。</summary>
public sealed class TestRegistry
{
    private readonly List<(string Name, Action Body)> _tests = new();

    public void Add(string name, Action body) => _tests.Add((name, body));

    public int Run(string? filter)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        int passed = 0;
        List<string> failures = new();
        foreach ((string name, Action body) in _tests)
        {
            if (!string.IsNullOrWhiteSpace(filter) &&
                !name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                body();
                passed++;
                Console.WriteLine($"[通过] {name}");
            }
            catch (Exception ex)
            {
                string detail = ex is TestFailureException ? ex.Message : ex.ToString();
                failures.Add($"{name}：{detail}");
                Console.WriteLine($"[失败] {name}：{detail}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"测试完成：通过 {passed} 项，失败 {failures.Count} 项。");
        if (failures.Count > 0)
        {
            Console.WriteLine("失败清单：");
            foreach (string failure in failures)
            {
                Console.WriteLine($"  - {failure}");
            }
        }

        return failures.Count == 0 ? 0 : 1;
    }
}
