// SPDX-FileCopyrightText: 2025 Helium Todo contributors
// SPDX-License-Identifier: GPL-3.0-only

using HeliumTodo.Domain.Models;

namespace HeliumTodo.Application.Dto;

public sealed record TodoListSnapshot
{
    public required IReadOnlyList<TodoItem> All{get; init;}
    public required int Total{get; init;}
    public required int Active{get; init;}
    public required int CompleteToday{get;init;}
     public required int Completed{get;init;}

     public static TodoListSnapshot Create(IReadOnlyList<TodoItem> all,DateTime today)
    {
        var tomorrow =today.AddDays(1);
        var active =0;
        var completetoday =0;

        foreach(var item in all)
        {
            if (item.IsCompleted)
            {
                if(item.CompletedAt >=today && item.CompletedAt < tomorrow)
                {
                    completetoday++;
                }
            }
            else
            {
                active++;
            }
        }
        return new TodoListSnapshot
        {
            All=all,
            Total=all.Count,
            Active=active,
            Completed=all.Count-active,
            CompleteToday=completetoday
        };  
    }
}