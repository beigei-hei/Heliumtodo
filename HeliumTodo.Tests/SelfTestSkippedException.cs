// SPDX-FileCopyrightText: 2025 Helium Todo contributors
//SPDX-License-Identifier: GPL-3.0-only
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