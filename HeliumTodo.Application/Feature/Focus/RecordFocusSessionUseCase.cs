// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using HeliumTodo.Domain.Models;
using HeliumTodo.Application.Abstractions.Repositories;
using HeliumTodo.Application.Contracts;
using HeliumTodo.Application.Dto;

namespace HeliumTodo.Application.Feature.Focus;

public sealed class RecordFocusSessionUseCase
{
    private readonly IFocusRepository _session;
    private readonly ITodoRepository _todo;

    public RecordFocusSessionUseCase(IFocusRepository session,ITodoRepository todo)
    {
        _session=session;
        _todo=todo;
    }
    public async Task<Result<FocusSession>> ExecuteAsync(RecordFocusSessionRequest req,CancellationToken ct=default)
    {
        var now=DateTime.Now;
        var startedAt=now-req.ActualDuration;
        FocusSession session;

        if(req.Reservation is{ } reservation)
        {
            reservation.StartedAt=startedAt;
            reservation.EndedAt=now;
            reservation.Status=FocusSessionStatus.Completed;
            reservation.InterruptionCount=req.InterruptionCount;
            if(req.StudyRoomCode is not null)
            {
                reservation.IsStudyRoomSession=true;
                reservation.StudyRoomCode=req.StudyRoomCode;
            }
            await _session.UpdateAsync(reservation,ct);
            session=reservation;
        }
        else
        {
            session=new FocusSession
            {
                Title=req.Title,
                TodoId=req.TodoId,
                PlannedStart=startedAt,
                PlannedDuration=req.PlannedDuration,
                StartedAt=startedAt,
                EndedAt=now,
                Status=FocusSessionStatus.Completed,
                InterruptionCount=req.InterruptionCount,
                IsStudyRoomSession=req.StudyRoomCode is not null,
                StudyRoomCode=req.StudyRoomCode
            };
            await _session.AddAsync(session,ct);
        }
        if(req.TodoId is int TodoId)
        {
            await _todo.AddFocusedTimeAsync(TodoId,req.ActualDuration,ct);
        }
        return Result<FocusSession>.Ok(session);
        
    }
}