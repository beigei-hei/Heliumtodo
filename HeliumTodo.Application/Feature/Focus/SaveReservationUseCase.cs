// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using HeliumTodo.Application.Abstractions.Repositories;
using HeliumTodo.Application.Contracts;
using HeliumTodo.Domain.Models;

namespace HeliumTodo.Application.Feature.Focus;

public sealed class SaveReservationUseCase
{
    private readonly IFocusRepository _sessions;
    public SaveReservationUseCase(IFocusRepository sessions)
    {
        _sessions=sessions;
    }

    public async Task<Result<FocusSession>> ExecuteAsync(FocusSession draft,CancellationToken ct = default)
    {
        if(!draft.Validate(out var error))
        {
            return Result<FocusSession>.Fail(error ??"数据不合法");
        }

        var saved=await _sessions.AddAsync(draft,ct);
        return Result<FocusSession>.Ok(saved);
    }
}