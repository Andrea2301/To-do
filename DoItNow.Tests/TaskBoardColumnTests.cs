using DoItNow.Localization;
using DoItNow.Models;
using DoItNow.ViewModels;
using System;
using Xunit;

namespace DoItNow.Tests;

/// <summary>
/// Verifica la agrupación por estado del tablero: las tareas vencidas se
/// agrupan con Pendientes y solo las completadas van a su propia columna.
/// </summary>
public class TaskBoardColumnTests
{
    [Fact]
    public void CompletedTasksGroupUnderCompleted()
    {
        Assert.Equal("Completed", TaskBoardColumn.GroupKeyFor(new TaskItem { State = State.Completed }));
        Assert.Equal("Completed", TaskBoardColumn.GroupKeyFor(new TaskItem { IsCompleted = true }));
    }

    [Fact]
    public void ActiveTasksGroupUnderActive()
    {
        Assert.Equal("Active", TaskBoardColumn.GroupKeyFor(new TaskItem { State = State.Active }));
    }

    [Theory]
    [InlineData(State.Pending)]
    [InlineData(State.Overdue)]
    public void PendingAndOverdueTasksGroupUnderPending(State state)
    {
        Assert.Equal("Pending", TaskBoardColumn.GroupKeyFor(new TaskItem { State = state }));
    }

    [Fact]
    public void CompletedFlagWinsOverOtherStates()
    {
        var task = new TaskItem { State = State.Pending };
        task.IsCompleted = true;

        Assert.Equal(State.Completed, task.State);
        Assert.Equal("Completed", TaskBoardColumn.GroupKeyFor(task));
    }

    [Fact]
    public void OverdueIsComputedFromDueDateOnlyForOpenTasks()
    {
        Assert.True(new TaskItem { DueDate = DateTime.Today.AddDays(-1) }.IsOverdue);
        Assert.False(new TaskItem { DueDate = DateTime.Today }.IsOverdue);
        Assert.False(new TaskItem { DueDate = DateTime.Today.AddDays(1) }.IsOverdue);

        var completed = new TaskItem { DueDate = DateTime.Today.AddDays(-2), IsCompleted = true };
        Assert.False(completed.IsOverdue);
    }

    [Fact]
    public void ColumnTitleFollowsActiveLanguage()
    {
        var column = new TaskBoardColumn("Pending", "Pendientes", canAdd: true);

        LocalizationService.Instance.SetLanguage(LocalizationService.English);
        try
        {
            Assert.Equal("Pending", column.Title);
        }
        finally
        {
            LocalizationService.Instance.SetLanguage(LocalizationService.Spanish);
        }

        Assert.Equal("Pendientes", column.Title);
    }

    [Fact]
    public void OnlyPendingAndActiveColumnsAllowAdding()
    {
        Assert.True(new TaskBoardColumn("Pending", "Pendientes", canAdd: true).CanAdd);
        Assert.True(new TaskBoardColumn("Active", "En curso", canAdd: true).CanAdd);
        Assert.False(new TaskBoardColumn("Completed", "Completadas", canAdd: false).CanAdd);
    }

    [Theory]
    [InlineData("Pending", State.Pending)]
    [InlineData("Active", State.Active)]
    [InlineData("Completed", State.Completed)]
    [InlineData("Overdue", State.Pending)]
    [InlineData("desconocido", State.Pending)]
    public void DroppingOnAColumnMapsToItsState(string key, State expected)
    {
        Assert.Equal(expected, TaskBoardColumn.StateFor(key));
    }
}
