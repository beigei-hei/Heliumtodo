// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using HeliumTodo.Application.Abstractions.Repositories;
using HeliumTodo.Application.Contracts;
using HeliumTodo.Domain.Models;

namespace HeliumTodo.Application.Feature.Focus;

public sealed class CancelReservationUseCase
{
    private readonly IFocusRepository _session;
    public CancelReservationUseCase(IFocusRepository session)
    {
        _session=session;
    }

    public async Task<Result> ExecuteAsync(int sessionId,CancellationToken ct = default)
    {
        await _session.DeleteAsync(sessionId,ct);
        return Result.Ok();
    }
}