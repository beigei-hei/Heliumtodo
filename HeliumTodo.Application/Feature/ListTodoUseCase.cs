// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using HeliumTodo.Application.Abstractions.Repositories;
using HeliumTodo.Application.Dto;

namespace HeliumTodo.Application.Feature.Todos;

public sealed class ListTodoUseCase
{
    private readonly ITodoRepository _todo;
    
    public ListTodoUseCase(ITodoRepository todo)
    {
        _todo=todo;
    }

    public async Task<TodoListSnapshot> ExecuteAsync(CancellationToken ct = default)
    {
        var all = await _todo.GetAllAsync(includecompleted:true,ct);
        return TodoListSnapshot.Create(all,DateTime.Today);
    }
}