// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using System.Net.Cache;
using HeliumTodo.Domain.Models;

namespace HeliumTodo.Application.Dto;

public sealed record RecordFocusSessionRequest
{
    public required string Title {get;init;}
    public required TimeSpan PlannedDuration{get;init;}
    public required TimeSpan ActualDuration{get;init;}
    public int InterruptionCount{get;init;}
    public int? TodoId{get;init;}

    public FocusSession? Reservation{get;init;}
    public string? StudyRoomCode{get;init;}
}