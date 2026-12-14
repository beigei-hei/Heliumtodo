// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using HeliumTodo.Application.Abstractions.Repositories;
using HeliumTodo.Application.Contracts;
using HeliumTodo.Domain.Models;

namespace HeliumTodo.Application.Feature.Todos;

public sealed class SaveTodoUseCase
{
    private readonly ITodoRepository _todos;
    public SaveTodoUseCase(ITodoRepository todos)
    {
        _todos=todos;
    }

    public async Task<Result<TodoItem>> ExecuteAsync(int? editingId,TodoItem draft,CancellationToken ct = default)
    {
        if(!draft.Validate(out var error))
        {
            return Result<TodoItem>.Fail(error ??"待办数据不合法");
        }

        if(editingId is int id)
        {
            draft.Id=id;
            await _todos.UpdateAsync(draft,ct);
            return Result<TodoItem>.Ok(draft);
        }

        var saved = await _todos.AddAsync(draft,ct);
        return Result<TodoItem>.Ok(saved);
    }
}