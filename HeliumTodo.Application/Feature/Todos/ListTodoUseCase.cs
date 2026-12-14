// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using HeliumTodo.Application.Abstractions.Repositories;
using HeliumTodo.Application.Dto;

namespace HeliumTodo.Application.Feature.Todos;

public sealed class ListTodoUseCase
{
    private readonly ITodoRepository _todos;
    
    public ListTodoUseCase(ITodoRepository todos)
    {
        _todos=todos;
    }

    public async Task<TodoListSnapshot> ExecuteAsync(CancellationToken ct = default)
    {
        var all = await _todos.GetAllAsync(includecompleted:true,ct);
        return TodoListSnapshot.Create(all,DateTime.Today);
    }
}