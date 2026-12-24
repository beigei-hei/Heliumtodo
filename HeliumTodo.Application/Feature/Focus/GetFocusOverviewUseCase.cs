// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using HeliumTodo.Application.Abstractions.Repositories;
using HeliumTodo.Application.Dto;

namespace HeliumTodo.Application.Feature.Focus;

public sealed class GetFocusOverviewUseCase
{
    private readonly IFocusRepository _session;
    private readonly ITodoRepository _todos;

    public GetFocusOverviewUseCase(IFocusRepository session,ITodoRepository todos)
    {
        _session=session;
        _todos=todos;
    }
    public async Task<FocusOverview> ExecuteAsync(CancellationToken ct = default)
    {
       var stats=await _session.GetStatsAsync();
       var today=DateOnly.FromDateTime(DateTime.Now);
       var todaysession=await _session.GetForDateAsync(today,ct);
       var reservation=await _session.GetReservedAsync(ct);
       var activetodo =await _todos.GetActiveAsync(ct);
       return FocusOverview.Create(stats,todaysession,reservation,activetodo);
    }
}