// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using System.Collections;
using HeliumTodo.Domain.Models;

namespace HeliumTodo.Application.Abstractions.Repositories;


public interface IFocusRepository
{
    Task<List<FocusSession>> GetAllAsync(CancellationToken ct=default);
    Task<List<FocusSession>> GetForDateAsync(DateOnly date,CancellationToken ct=default);
    Task<List<FocusSession>> GetReservedAsync(CancellationToken ct=default);
    Task<FocusSession> AddAsync(FocusSession session,CancellationToken ct=default);
    Task UpdateAsync(FocusSession session,CancellationToken ct=default);
    Task DeleteAsync(int id,CancellationToken ct=default);
    Task<TimeSpan> GetTodayTotalAsync(CancellationToken ct=default);
    Task<int> GetTodayCountAsync(CancellationToken ct=default);
    Task<(TimeSpan Today,int TodayCount,TimeSpan AllTime)> GetStatsAsync(CancellationToken ct=default);
}