// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using System.Dynamic;
using HeliumTodo.Domain.Models;

namespace HeliumTodo.Application.Dto;

public sealed record FocusOverview
{
    public required TimeSpan TodayTotal{get;init;}
    public required int TodayCount{get;init;}
    public required TimeSpan AllTime{get;init;}
    public required int InterruptionTotal{get;init;}
    public required IReadOnlyList<FocusSession> TodaySessions{get;init;}
    public required IReadOnlyList<FocusSession> Reservations{get;init;}
    public required IReadOnlyList<TodoItem> AvailableTodos{get;init;}

    public static FocusOverview Create((TimeSpan Today,int TodayCount,TimeSpan Alltime)stats,
    IReadOnlyList<FocusSession>todaysessions,IReadOnlyList<FocusSession>reservations,
    IReadOnlyList<TodoItem> activetodos)
    {
        var completed=todaysessions
            .Where(s => s.Status==FocusSessionStatus.Completed)
            .OrderByDescending(s =>s.EndedAt == s.PlannedStart)
            .ToList();
        
        return new FocusOverview
        {
            TodayTotal=stats.Today,
            TodayCount=stats.TodayCount,
            AllTime=stats.Alltime,
            InterruptionTotal=todaysessions.Sum(s=> s.InterruptionCount),
            TodaySessions=completed,
            Reservations=reservations,
            AvailableTodos=activetodos.Take(30).ToList()
        };
    }
}