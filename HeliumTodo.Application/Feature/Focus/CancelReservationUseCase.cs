// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using HeliumTodo.Application.Abstractions.Repositories;
using HeliumTodo.Application.Contracts;

namespace HeliumTodo.Application.Feature.Focus;

public sealed class CancelReservationUseCase(IFocusRepository sessions)
{
    private readonly IFocusRepository _session=sessions;
    

    public async Task<Result> ExecuteAsync(int sessionId,CancellationToken ct = default)
    {
        await _session.DeleteAsync(sessionId,ct);
        return Result.Ok();
    }
}