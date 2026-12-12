using CommunityToolkit.Mvvm.ComponentModel;
using DoItNow.Localization;
using DoItNow.Models;
using DoItNow.Services;
using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DoItNow.ViewModels
{
    /// <summary>Tono visual de la fecha límite de una fila del widget.</summary>
    public enum WidgetDueTone
    {
        Later,
        Tomorrow,
        Today,
        Overdue
    }

    /// <summary>
    /// Fila ya preparada para pintar: guarda la tarea real y la etiqueta corta
    /// ("HOY", "MAÑ", "VENCIDA"…) que corresponde a su fecha.
    /// </summary>
    public sealed class WidgetTaskRow
    {
        public WidgetTaskRow(TaskItem task, DateTime today)
        {
            Task = task;

            var due = task.DueDate.Date;
            var culture = CultureInfo.CurrentCulture;

            if (due < today)
            {
                DueTone = WidgetDueTone.Overdue;
                DueLabel = Loc.T("Vencida").ToUpper(culture);
            }
            else if (due == today)
            {
                DueTone = WidgetDueTone.Today;
                DueLabel = Loc.T("Hoy").ToUpper(culture);
            }
            else if (due == today.AddDays(1))
            {
                DueTone = WidgetDueTone.Tomorrow;
                DueLabel = Loc.T("MAÑ").ToUpper(culture);
            }
            else if (due <= today.AddDays(7))
            {
                DueTone = WidgetDueTone.Later;
                DueLabel = due.ToString("ddd", culture)
                    .Replace(".", string.Empty)
                    .ToUpper(culture);
            }
            else
            {
                DueTone = WidgetDueTone.Later;
                DueLabel = due.ToString("d MMM", culture)
                    .Replace(".", string.Empty)
                    .ToUpper(culture);
            }
        }

        public TaskItem Task { get; }
        public string Title => Task.Title;
        public Priority Priority => Task.Priority;
        public string DueLabel { get; }
        public WidgetDueTone DueTone { get; }
    }

    /// <summary>
    /// Estado del widget de escritorio. Solo usa métricas reales de la base:
    /// pendientes, completadas hoy, en curso y las que vencen hoy. La lista se
    /// limita a cinco filas, con las vencidas primero.
    /// </summary>
    public partial class WidgetViewModel : ObservableObject, IDisposable
    {
        public const int MaxVisibleTasks = 5;

        private readonly TaskService _taskService;
        private readonly SemaphoreSlim _loadGate = new(1, 1);
        private bool _disposed;

        [ObservableProperty] private int _pendingCount;
        [ObservableProperty] private int _completedToday;
        [ObservableProperty] private int _activeCount;
        [ObservableProperty] private int _dueTodayCount;
        [ObservableProperty] private int _overdueCount;
        [ObservableProperty] private double _completionPercentage;
        [ObservableProperty] private string _clockHours = string.Empty;
        [ObservableProperty] private string _clockMinutes = string.Empty;
        [ObservableProperty] private string _dateLabel = string.Empty;
        [ObservableProperty] private string _greeting = string.Empty;
        [ObservableProperty] private string _newTaskTitle = string.Empty;

        public ObservableCollection<WidgetTaskRow> Rows { get; } = new();

        public bool HasTasks => Rows.Count > 0;
        public bool IsEmpty => Rows.Count == 0;

        public string SummaryLabel => Loc.F("{0} de {1}", Rows.Count, PendingCount);
        public string PendingLabel => Lower("PENDIENTES");
        public string DoneTodayLabel => Lower("Hechas hoy");
        public string InProgressLabel => Lower("En curso");
        public string DueTodayLabel => Lower("Vence hoy");
        public string ProgressLabel => Lower("Progreso hoy");
        public string TasksLabel => Lower("tareas");
        public string EmptyTitle => Lower("Sin tareas pendientes");
        public string EmptySubtitle => Lower("Todo al día");
        public string QuickAddHint => Loc.T("Añadir tarea") + "…";
        public string RingTooltip => Loc.T("Progreso de hoy");

        public WidgetViewModel(TaskService? taskService = null)
        {
            _taskService = taskService ?? new TaskService();
            LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
            RefreshClock();
        }

        /// <summary>Recalcula métricas y filas visibles desde la base del perfil.</summary>
        public async Task LoadAsync()
        {
            if (_disposed || !await _loadGate.WaitAsync(0))
                return;

            try
            {
                var today = DateTime.Today;
                var pending = await _taskService.GetPendingTasksAsync();

                PendingCount = pending.Count;
                CompletedToday = await _taskService.GetCompletedTodayCountAsync();
                ActiveCount = await _taskService.GetActiveCountAsync();
                OverdueCount = pending.Count(t => t.DueDate.Date < today);
                DueTodayCount = pending.Count(t => t.DueDate.Date == today);

                // Progreso de la carga de hoy: lo hecho hoy frente a lo que sigue
                // abierto para hoy o ya vencido. Se acota para que nunca desborde.
                var todayScope = CompletedToday + OverdueCount + DueTodayCount;
                CompletionPercentage = todayScope <= 0
                    ? 0
                    : Math.Clamp(CompletedToday * 100.0 / todayScope, 0, 100);

                Rows.Clear();
                var visible = pending
                    .OrderBy(t => t.DueDate.Date < today ? 0 : 1)
                    .ThenBy(t => t.DueDate.Date)
                    .ThenByDescending(t => t.Priority)
                    .ThenBy(t => t.Title, StringComparer.CurrentCultureIgnoreCase)
                    .Take(MaxVisibleTasks);

                foreach (var task in visible)
                {
                    Rows.Add(new WidgetTaskRow(task, today));
                }

                OnPropertyChanged(nameof(HasTasks));
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(SummaryLabel));
            }
            finally
            {
                _loadGate.Release();
            }
        }

        /// <summary>Añade una tarea rápida con prioridad media y vencimiento hoy.</summary>
        public async Task<bool> AddTaskAsync()
        {
            var title = (NewTaskTitle ?? string.Empty).Trim();
            if (title.Length == 0)
                return false;

            if (title.Length > 200)
                title = title.Substring(0, 200);

            await _taskService.AddTaskAsync(new TaskItem
            {
                Title = title,
                Priority = Priority.Medium,
                Category = TaskCategory.Personal,
                State = State.Pending,
                DueDate = DateTime.Today
            });

            NewTaskTitle = string.Empty;
            await LoadAsync();
            return true;
        }

        /// <summary>Marca la fila como completada y refresca los contadores.</summary>
        public async Task CompleteTaskAsync(WidgetTaskRow? row)
        {
            if (row == null || _disposed)
                return;

            await _taskService.MarkCompletedAsync(row.Task.Id);
            await LoadAsync();
        }

        /// <summary>Actualiza reloj, fecha y saludo sin tocar la base.</summary>
        public void RefreshClock()
        {
            var now = DateTime.Now;
            var culture = CultureInfo.CurrentCulture;

            ClockHours = now.ToString("HH", CultureInfo.InvariantCulture);
            ClockMinutes = now.ToString("mm", CultureInfo.InvariantCulture);
            DateLabel = now.ToString("ddd d MMM", culture).ToLower(culture);

            var key = now.Hour switch
            {
                < 12 => "buenos días",
                < 18 => "buenas tardes",
                _ => "buenas noches"
            };

            var name = AppSession.CurrentProfile?.DisplayName;
            Greeting = string.IsNullOrWhiteSpace(name)
                ? Loc.T(key)
                : Loc.F("{0}, {1}", Loc.T(key), name);
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            LocalizationService.Instance.LanguageChanged -= OnLanguageChanged;
            _loadGate.Dispose();
        }

        private void OnLanguageChanged(object? sender, EventArgs e)
        {
            if (_disposed)
                return;

            RefreshClock();
            RaiseLocalizedLabels();
            _ = LoadAsync();
        }

        private void RaiseLocalizedLabels()
        {
            OnPropertyChanged(nameof(SummaryLabel));
            OnPropertyChanged(nameof(PendingLabel));
            OnPropertyChanged(nameof(DoneTodayLabel));
            OnPropertyChanged(nameof(InProgressLabel));
            OnPropertyChanged(nameof(DueTodayLabel));
            OnPropertyChanged(nameof(ProgressLabel));
            OnPropertyChanged(nameof(TasksLabel));
            OnPropertyChanged(nameof(EmptyTitle));
            OnPropertyChanged(nameof(EmptySubtitle));
            OnPropertyChanged(nameof(QuickAddHint));
            OnPropertyChanged(nameof(RingTooltip));
        }

        private static string Lower(string source) =>
            Loc.T(source).ToLower(CultureInfo.CurrentCulture);
    }
}
