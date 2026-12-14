// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using HeliumTodo.Application.Abstractions.Repositories;
using HeliumTodo.Application.Contracts;
using HeliumTodo.Domain.Models;

namespace HeliumTodo.Application.Feature.Todos;

public sealed class ToggleTodoUseCase
{
    private readonly ITodoRepository _todos;

    public ToggleTodoUseCase(ITodoRepository todos)
    {
        _todos=todos;
    }

    public async Task<Result<TodoItem>> ExecuteAsync(int todoId,CancellationToken ct=default)
    {
        var updated = await _todos.ToggleCompletedAsync(todoId,ct);
        return updated is null
            ? Result<TodoItem>.Fail("待办不存在")
            : Result<TodoItem>.Ok(updated);
    }
}