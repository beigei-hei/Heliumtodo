// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using HeliumTodo.Domain.Models;

namespace HeliumTodo.Application.Abstractions.Repositories;


public interface ITodoRepository
{
    Task<List<TodoItem>> GetAllAsync(bool includecompleted=true,CancellationToken ct=default);
    Task<List<TodoItem>> GetActiveAsync(CancellationToken ct=default);
    Task<List<TodoItem>> GetForDateAsync(DateOnly date,CancellationToken ct=default);
    Task<TodoItem?> GetByIdAsync(int id,CancellationToken ct=default);
    Task<TodoItem> AddAsync(TodoItem item,CancellationToken ct=default);
    Task UpdateAsync (TodoItem item,CancellationToken ct=default);
    Task<TodoItem?> ToggleCompletedAsync(int id,CancellationToken ct=default);
    Task DeleteAsync(int id ,CancellationToken ct=default);
    Task AddFocusedTimeAsync(int todoid,TimeSpan duration,CancellationToken ct=default);
    Task<(int Total,int Active,int CompletedToday)> GetStatsAsync(CancellationToken ct=default); 
}