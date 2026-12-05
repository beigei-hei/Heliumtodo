namespace HeliumTodo.Tests;

internal sealed class SelfTestSkippedException(string reason)
    : Exception(reason);

internal static class SelfTest
{
    public static void SkipIf(string? reason)
    {
        if (reason is not null)
            throw new SelfTestSkippedException(reason);
    }
}