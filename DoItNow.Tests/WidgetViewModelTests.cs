using DoItNow.Localization;
using DoItNow.Models;
using DoItNow.Services;
using DoItNow.ViewModels;
using System;
using System.Threading.Tasks;
using Xunit;

namespace DoItNow.Tests;

/// <summary>
/// El widget solo debe mostrar datos reales: métricas de la base, cinco filas
/// como máximo y las vencidas primero. Estas pruebas usan una SQLite temporal.
/// </summary>
public class WidgetViewModelTests
{
    private static async Task<TaskService> FreshServiceAsync()
    {
        var service = new TaskService();

        // TaskService siembra datos cuando la base está vacía; los quitamos para
        // que cada prueba parta de cero.
        foreach (var task in await service.GetAllTasksAsync())
            await service.DeleteTaskAsync(task.Id);

        return service;
    }

    [Fact]
    public async Task LoadAsync_UsesRealCountersAndSortsOverdueFirst()
    {
        using var env = new TestEnvironment();
        var service = await FreshServiceAsync();
        var today = DateTime.Today;

        await service.AddTaskAsync(new TaskItem
        {
            Title = "Futura",
            DueDate = today.AddDays(2),
            Priority = Priority.High,
            State = State.Pending
        });

        await service.AddTaskAsync(new TaskItem
        {
            Title = "Hoy baja",
            DueDate = today,
            Priority = Priority.Low,
            State = State.Pending
        });

        await service.AddTaskAsync(new TaskItem
        {
            Title = "Vencida media",
            DueDate = today.AddDays(-1),
            Priority = Priority.Medium,
            State = State.Active
        });

        await service.AddTaskAsync(new TaskItem
        {
            Title = "Hecha",
            DueDate = today,
            State = State.Pending,
            IsCompleted = true
        });

        using var viewModel = new WidgetViewModel(service);
        await viewModel.LoadAsync();

        Assert.Equal(3, viewModel.PendingCount);
        Assert.Equal(1, viewModel.CompletedToday);
        Assert.Equal(1, viewModel.ActiveCount);
        Assert.Equal(1, viewModel.DueTodayCount);
        Assert.Equal(1, viewModel.OverdueCount);
        Assert.Equal(33.33, viewModel.CompletionPercentage, 1);

        Assert.Equal(3, viewModel.Rows.Count);
        Assert.Equal("Vencida media", viewModel.Rows[0].Title);
        Assert.Equal(WidgetDueTone.Overdue, viewModel.Rows[0].DueTone);
        Assert.Equal("Hoy baja", viewModel.Rows[1].Title);
        Assert.Equal(WidgetDueTone.Today, viewModel.Rows[1].DueTone);
        Assert.Equal("Futura", viewModel.Rows[2].Title);
    }

    [Fact]
    public async Task LoadAsync_KeepsFiveRowsWithOverdueThenPriorityOrder()
    {
        using var env = new TestEnvironment();
        var service = await FreshServiceAsync();
        var today = DateTime.Today;

        await service.AddTaskAsync(new TaskItem
        {
            Title = "z-vencida", DueDate = today.AddDays(-1), Priority = Priority.Low, State = State.Pending
        });

        var tasks = new[]
        {
            ("a-baja", Priority.Low),
            ("b-alta", Priority.High),
            ("c-media", Priority.Medium),
            ("d-alta", Priority.High),
            ("e-baja", Priority.Low),
            ("f-media", Priority.Medium)
        };

        foreach (var (title, priority) in tasks)
        {
            await service.AddTaskAsync(new TaskItem
            {
                Title = title,
                DueDate = today,
                Priority = priority,
                State = State.Pending
            });
        }

        using var viewModel = new WidgetViewModel(service);
        await viewModel.LoadAsync();

        Assert.Equal(WidgetViewModel.MaxVisibleTasks, viewModel.Rows.Count);
        Assert.Equal("z-vencida", viewModel.Rows[0].Title);
        Assert.Equal("b-alta", viewModel.Rows[1].Title);
        Assert.Equal("d-alta", viewModel.Rows[2].Title);
        Assert.Equal("c-media", viewModel.Rows[3].Title);
        Assert.Equal("f-media", viewModel.Rows[4].Title);
    }

    [Fact]
    public async Task AddTaskAsync_TrimsTitleAndUsesTodayMediumPriority()
    {
        using var env = new TestEnvironment();
        var service = await FreshServiceAsync();
        using var viewModel = new WidgetViewModel(service);
        await viewModel.LoadAsync();

        viewModel.NewTaskTitle = "   ";
        Assert.False(await viewModel.AddTaskAsync());

        viewModel.NewTaskTitle = "  Comprar pan  ";
        Assert.True(await viewModel.AddTaskAsync());

        var pending = await service.GetPendingTasksAsync();
        var task = Assert.Single(pending);
        Assert.Equal("Comprar pan", task.Title);
        Assert.Equal(Priority.Medium, task.Priority);
        Assert.Equal(DateTime.Today, task.DueDate.Date);
        Assert.Equal(string.Empty, viewModel.NewTaskTitle);
        Assert.Single(viewModel.Rows);
        Assert.True(viewModel.HasTasks);
    }

    [Fact]
    public async Task CompleteTaskAsync_MarksDoneAndRemovesRow()
    {
        using var env = new TestEnvironment();
        var service = await FreshServiceAsync();
        using var viewModel = new WidgetViewModel(service);

        viewModel.NewTaskTitle = "Enviar propuesta";
        await viewModel.AddTaskAsync();

        var row = Assert.Single(viewModel.Rows);
        await viewModel.CompleteTaskAsync(row);

        Assert.Empty(viewModel.Rows);
        Assert.Equal(0, viewModel.PendingCount);
        Assert.Equal(1, viewModel.CompletedToday);
        Assert.True(viewModel.IsEmpty);

        var stored = Assert.Single(await service.GetAllTasksAsync());
        Assert.True(stored.IsCompleted);
    }

    [Fact]
    public void DueLabels_FollowLanguageAndRemainShort()
    {
        var today = DateTime.Today;
        var tomorrow = new TaskItem { DueDate = today.AddDays(1) };
        var overdue = new TaskItem { DueDate = today.AddDays(-1) };
        var now = new TaskItem { DueDate = today };

        LocalizationService.Instance.SetLanguage(LocalizationService.Spanish);
        try
        {
            Assert.Equal("HOY", new WidgetTaskRow(now, today).DueLabel);
            Assert.Equal("MAÑ", new WidgetTaskRow(tomorrow, today).DueLabel);
            Assert.Equal("VENCIDA", new WidgetTaskRow(overdue, today).DueLabel);
        }
        finally
        {
            LocalizationService.Instance.SetLanguage(LocalizationService.Spanish);
        }

        LocalizationService.Instance.SetLanguage(LocalizationService.English);
        try
        {
            Assert.Equal("TODAY", new WidgetTaskRow(now, today).DueLabel);
            Assert.Equal("TMRW", new WidgetTaskRow(tomorrow, today).DueLabel);
            Assert.Equal("OVERDUE", new WidgetTaskRow(overdue, today).DueLabel);
        }
        finally
        {
            LocalizationService.Instance.SetLanguage(LocalizationService.Spanish);
        }
    }
}
