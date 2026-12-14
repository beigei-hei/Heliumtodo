// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using HeliumTodo.Application.Abstractions.Repositories;
using HeliumTodo.Application.Contracts;
using HeliumTodo.Domain.Models;

namespace HeliumTodo.Application.Feature.Todos;

public sealed class DeleteTodoUseCase
{
    private readonly ITodoRepository _todos;

    public DeleteTodoUseCase(ITodoRepository todos)
    {
        _todos=todos;
    }

    public async Task<Result> ExecuteAsync(int todoId,CancellationToken ct=default)
    {
        await _todos.DeleteAsync(todoId,ct);
        return Result.Ok();
    }
}