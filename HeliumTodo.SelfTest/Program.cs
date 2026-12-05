// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using System.Runtime.CompilerServices;
using System.Diagnostics;
using System.Reflection;
using Xunit;

namespace HeliumTodo.SelfTest;

/// <summary>
/// 极简测试运行器：用反射找出带 [Fact] 的方法，逐个调用。
///
/// 它不依赖 VSTest，所以不会遇到「测试宿主进程附加失败」的问题。
/// 退出码：0 = 全部通过，1 = 有失败。
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        // 默认扫描 HeliumTodo.Tests 这个程序集
        var assemblyName = args.Length > 0 ? args[0] : "HeliumTodo.Tests";

        Assembly assembly;
        try
        {
            assembly = Assembly.Load(assemblyName);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[错误] 加载程序集 {assemblyName} 失败：{ex.Message}");
            return 1;
        }

        Console.WriteLine("══════════════════════════════════════════════════════");
        Console.WriteLine($"  Helium Todo 自检 · 程序集 {assembly.FullName}");
        Console.WriteLine("══════════════════════════════════════════════════════");
        Console.WriteLine();

        var testMethods = DiscoverTests(assembly);
        if (testMethods.Count == 0)
        {
            Console.WriteLine("[警告] 没有找到任何测试方法。");
            return 1;
        }

        var passed = 0;
        var skipped = new List<(string Name, string Reason)>();
        var failed = new List<(string Name, Exception Error)>();
        var stopwatch = Stopwatch.StartNew();

        // 按类名分组输出，看起来更清楚
        foreach (var group in testMethods.GroupBy(t => t.DeclaringType?.Name ?? "(未知类)"))
        {
            Console.WriteLine($"── {group.Key} ──");

            foreach (var method in group)
            {
                var displayName = method.Name.Replace('_', ' ');

                try
                {
                    InvokeTest(method);
                    passed++;
                    Console.WriteLine($"  [通过] {displayName}");
                }
                catch (Exception ex)
                {
                    // 反射调用会把真实异常包在 TargetInvocationException 里，要拆开
                    var real = ex is TargetInvocationException { InnerException: not null }
                        ? ex.InnerException
                        : ex;
                    if (real.GetType().FullName == "HeliumTodo.Tests.SelfTestSkippedException")
                    {
                        skipped.Add(($"{group.Key}.{method.Name}", real.Message));
                        Console.WriteLine($"  [跳过] {displayName}: {real.Message}");
                        continue;
                    }

                    failed.Add(($"{group.Key}.{method.Name}", real));
                    Console.WriteLine($"  [失败] {displayName}");
                    Console.WriteLine($"         {real.GetType().Name}: {real.Message}");
                    // DbUpdateException 这类包装异常，真正有用的信息在 InnerException 里
                    for (var inner = real.InnerException; inner is not null; inner = inner.InnerException)
                    {
                        Console.WriteLine($"          ↳ {inner.GetType().Name}: {inner.Message}");
                    }
                }
            }

            Console.WriteLine();
        }

        stopwatch.Stop();

        // ── 汇总 ──
        Console.WriteLine("══════════════════════════════════════════════════════");
        Console.WriteLine($"  合计 {testMethods.Count} 个测试 · 通过 {passed} · 跳过 {skipped.Count} · 失败 {failed.Count}" +
                  $" · 用时 {stopwatch.ElapsedMilliseconds} ms");

        if (skipped.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("跳过的测试：");
            foreach (var item in skipped)
            {
                Console.WriteLine($"  [跳过] {item.Name}");
                Console.WriteLine($"         原因：{item.Reason}");
            }
        }
        Console.WriteLine("══════════════════════════════════════════════════════");

        if (failed.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("失败详情：");
            foreach (var (name, error) in failed)
            {
                Console.WriteLine();
                Console.WriteLine($"▸ {name}");
                Console.WriteLine($"  {error.GetType().Name}: {error.Message}");
                for (var inner = error.InnerException; inner is not null; inner = inner.InnerException)
                {
                    Console.WriteLine($"  ↳ {inner.GetType().Name}: {inner.Message}");
                }
                if (!string.IsNullOrWhiteSpace(error.StackTrace))
                {
                    var firstLine = error.StackTrace!
                        .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                        .FirstOrDefault(l => l.Contains("HeliumTodo.Tests"));
                    if (firstLine is not null)
                    {
                        Console.WriteLine($"  位置：{firstLine.Trim()}");
                    }
                }
            }
            return 1;
        }

        Console.WriteLine();
        Console.WriteLine(skipped.Count > 0
        ? "测试完成（存在跳过项）"
        : "全部通过 ✔");
        return 0;
    }

    /// <summary>找出手上所有带 [Fact] 的公开无参方法。</summary>
    private static List<MethodInfo> DiscoverTests(Assembly assembly)
    {
        return assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            .Where(m => m.GetCustomAttribute<FactAttribute>() is not null)
            .Where(m => m.GetParameters().Length == 0)
            .OrderBy(m => m.DeclaringType?.Name)
            .ThenBy(m => m.Name)
            .ToList();
    }

    /// <summary>调用一个测试方法（每个测试都用新的实例，和 xunit 的行为一致）。</summary>
    private static void InvokeTest(MethodInfo method)
    {
        // async void 无法等待，必须明确拒绝，避免假绿。
        if (method.ReturnType == typeof(void) &&
            method.GetCustomAttribute<AsyncStateMachineAttribute>() is not null)
        {
            throw new InvalidOperationException(
                $"测试方法 {method.Name} 不支持 async void，请改用 async Task。");
        }

        var instance = Activator.CreateInstance(method.DeclaringType!);

        try
        {
            var result = method.Invoke(instance, null);

            if (result is Task task)
            {
                task.GetAwaiter().GetResult();
            }
            else if (result is ValueTask valueTask)
            {
                valueTask.GetAwaiter().GetResult();
            }
            else if (result is not null &&
                    result.GetType().IsGenericType &&
                    result.GetType().GetGenericTypeDefinition() == typeof(ValueTask<>))
            {
                var asTask = (Task)result.GetType()
                    .GetMethod("AsTask")!
                    .Invoke(result, null)!;

                asTask.GetAwaiter().GetResult();
            }
        }
        finally
        {
            (instance as IDisposable)?.Dispose();
        }
    }
}
