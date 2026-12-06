using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DoItNow.Localization;
using DoItNow.Models;
using DoItNow.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace DoItNow.ViewModels
{
    public partial class DashboardViewModel : ObservableObject
    {
        private readonly TaskService _taskService;

        [ObservableProperty] private int _completedToday;
        [ObservableProperty] private int _pendingCount;
        [ObservableProperty] private int _overdueCount;
        [ObservableProperty] private int _totalCount;
        [ObservableProperty] private double _completionPercentage;
        [ObservableProperty] private string _greeting = string.Empty;
        [ObservableProperty] private string _motivationText = string.Empty;
        [ObservableProperty] private bool _hasUpcomingTasks;

        public ObservableCollection<TaskItem> UpcomingTasks { get; } = new();
        public ObservableCollection<TaskItem> OverdueTasks { get; } = new();

        public DashboardViewModel(TaskService taskService)
        {
            _taskService = taskService;
            SetGreeting();
            _ = LoadStatsAsync();
        }

        private void SetGreeting()
        {
            var hour = DateTime.Now.Hour;
            Greeting = hour switch
            {
                < 12 => Loc.T("¡Buenos días! 🌅"),
                < 18 => Loc.T("¡Buenas tardes! ☀️"),
                _ => Loc.T("¡Buenas noches! 🌙")
            };
        }

        private void SetMotivation(int completed, int pending)
        {
            MotivationText = (completed, pending) switch
            {
                ( > 0, 0) => Loc.T("¡Increíble! Completaste todo 🎉"),
                ( > 5, _) => Loc.T("¡Gran avance hoy! Sigue así 💪"),
                ( > 0, _) => Loc.F("{0} completadas, ¡tú puedes! 🚀", completed),
                (0, 0)    => Loc.T("Sin tareas — ¡agrega tu primera! ✨"),
                _         => Loc.F("{0} tarea(s) esperando tu atención", pending)
            };
        }

        [RelayCommand]
        public async Task LoadStatsAsync()
        {
            CompletedToday = await _taskService.GetCompletedTodayCountAsync();
            PendingCount   = await _taskService.GetPendingCountAsync();
            OverdueCount   = await _taskService.GetOverdueCountAsync();
            TotalCount     = await _taskService.GetTotalCountAsync();

            CompletionPercentage = TotalCount > 0
                ? Math.Round((double)CompletedToday / TotalCount * 100, 1)
                : 0;

            SetMotivation(CompletedToday, PendingCount);

            var pending = await _taskService.GetPendingTasksAsync();
            OverdueTasks.Clear();
            UpcomingTasks.Clear();
            foreach (var t in pending)
            {
                if (t.DueDate.Date < DateTime.Today)
                    OverdueTasks.Add(t);
            }

            // Próximas: pendientes de días futuros, ordenadas por fecha.
            foreach (var t in pending
                .Where(t => t.DueDate.Date > DateTime.Today)
                .OrderBy(t => t.DueDate)
                .ThenByDescending(t => t.Priority)
                .Take(8))
            {
                UpcomingTasks.Add(t);
            }

            HasUpcomingTasks = UpcomingTasks.Count > 0;
        }

        /// <summary>Recalcula saludo, motivación y listas tras cambiar de idioma.</summary>
        public void RefreshLocalization()
        {
            SetGreeting();
            _ = LoadStatsAsync();
        }
    }
}
