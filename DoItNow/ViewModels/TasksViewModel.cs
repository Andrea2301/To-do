using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DoItNow.Localization;
using DoItNow.Models;
using DoItNow.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace DoItNow.ViewModels
{
    /// <summary>
    /// ViewModel interactivo para la gestión y filtrado en tiempo real de Tareas.
    /// </summary>
    public partial class TasksViewModel : ObservableObject
    {
        private readonly TaskService _taskService;

        // Notifica a MainViewModel / Dashboard cuando una tarea cambia para actualizar métricas en vivo
        public event Action? TaskChanged;

        // --- Colecciones ---
        public ObservableCollection<TaskItem> Tasks { get; } = new();
        public ObservableCollection<TaskItem> FilteredTasks { get; } = new();

        /// <summary>Columnas del tablero: Pendientes, En curso y Completadas.</summary>
        public ObservableCollection<TaskBoardColumn> BoardColumns { get; } = new()
        {
            new TaskBoardColumn("Pending", "Pendientes", canAdd: true),
            new TaskBoardColumn("Active", "En curso", canAdd: true),
            new TaskBoardColumn("Completed", "Completadas", canAdd: false)
        };

        // --- Propiedades reactivas ---
        [ObservableProperty] private string _newTitle = string.Empty;
        [ObservableProperty] private string _newDescription = string.Empty;
        [ObservableProperty] private Priority _newPriority = Priority.High;
        [ObservableProperty] private TaskCategory _newCategory = TaskCategory.Health;
        [ObservableProperty] private DateTime _newDueDate = DateTime.Today;
        [ObservableProperty] private TaskItem? _selectedTask;
        [ObservableProperty] private bool _isEditing;
        [ObservableProperty] private bool _isFormVisible;
        [ObservableProperty] private bool _hasFilteredTasks;

        /// <summary>Vista activa: Board (tablero) o List (tarjetas).</summary>
        [ObservableProperty] private string _viewMode = "Board";

        /// <summary>Estado con el que se creará la tarea desde una columna.</summary>
        [ObservableProperty] private State _newState = State.Pending;

        // Filtros reactivos
        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private TaskCategory? _selectedCategoryFilter;
        [ObservableProperty] private DateTime? _selectedDateFilter;

        /// <summary>Opción del selector de categorías (incluye "Todas").</summary>
        public sealed class CategoryFilterOption : ObservableObject
        {
            public CategoryFilterOption(string key, TaskCategory? value)
            {
                Key = key;
                Value = value;
            }

            public string Key { get; }
            public TaskCategory? Value { get; }
            public string Label => Loc.T(Key);

            public void RefreshLocalization() => OnPropertyChanged(nameof(Label));
        }

        public IReadOnlyList<CategoryFilterOption> CategoryFilterOptions { get; } = new[]
        {
            new CategoryFilterOption("Todas", null),
            new CategoryFilterOption("Trabajo", TaskCategory.Work),
            new CategoryFilterOption("Salud", TaskCategory.Health),
            new CategoryFilterOption("Estudio", TaskCategory.Study),
            new CategoryFilterOption("Personal", TaskCategory.Personal),
            new CategoryFilterOption("Otros", TaskCategory.Other)
        };

        [ObservableProperty] private CategoryFilterOption _selectedCategoryOption;

        private bool _syncingCategoryFilter;

        // Listas para los ComboBox
        public IEnumerable<Priority> Priorities => Enum.GetValues<Priority>();
        public IEnumerable<TaskCategory> Categories => Enum.GetValues<TaskCategory>();

        public TasksViewModel(TaskService taskService)
        {
            _taskService = taskService;
            _selectedCategoryOption = CategoryFilterOptions[0];
            _ = LoadTasksAsync();
        }

        partial void OnSearchTextChanged(string value) => ApplyFilter();
        partial void OnSelectedDateFilterChanged(DateTime? value) => ApplyFilter();

        partial void OnSelectedCategoryOptionChanged(CategoryFilterOption value)
        {
            if (_syncingCategoryFilter) return;

            _syncingCategoryFilter = true;
            SelectedCategoryFilter = value?.Value;
            _syncingCategoryFilter = false;
        }

        partial void OnSelectedCategoryFilterChanged(TaskCategory? value)
        {
            if (!_syncingCategoryFilter)
            {
                _syncingCategoryFilter = true;
                SelectedCategoryOption = CategoryFilterOptions
                    .FirstOrDefault(o => o.Value == value) ?? CategoryFilterOptions[0];
                _syncingCategoryFilter = false;
            }

            ApplyFilter();
        }

        public async Task LoadTasksAsync()
        {
            var tasks = await _taskService.GetAllTasksAsync();
            Tasks.Clear();
            foreach (var t in tasks) Tasks.Add(t);
            ApplyFilter();
        }

        public void ApplyFilter()
        {
            FilteredTasks.Clear();
            var query = Tasks.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                var term = SearchText.Trim().ToLowerInvariant();
                query = query.Where(t => t.Title.ToLowerInvariant().Contains(term) ||
                                         t.Description.ToLowerInvariant().Contains(term));
            }

            if (SelectedCategoryFilter.HasValue)
            {
                query = query.Where(t => t.Category == SelectedCategoryFilter.Value);
            }

            if (SelectedDateFilter.HasValue)
            {
                query = query.Where(t => t.DueDate.Date == SelectedDateFilter.Value.Date);
            }

            foreach (var t in query)
            {
                FilteredTasks.Add(t);
            }

            HasFilteredTasks = FilteredTasks.Count > 0;
            RebuildBoard();
        }

        /// <summary>Reparte las tareas filtradas entre las columnas del tablero.</summary>
        public void RebuildBoard()
        {
            foreach (var column in BoardColumns)
            {
                column.Tasks.Clear();
                column.RefreshCount();
            }

            foreach (var task in FilteredTasks)
            {
                var key = TaskBoardColumn.GroupKeyFor(task);
                var column = BoardColumns.FirstOrDefault(c => c.StateKey == key) ?? BoardColumns[0];
                column.Tasks.Add(task);
            }

            foreach (var column in BoardColumns)
                column.RefreshCount();
        }

        [RelayCommand]
        public void FilterByCategory(string categoryName)
        {
            if (string.Equals(categoryName, "All", StringComparison.OrdinalIgnoreCase))
            {
                SelectedCategoryFilter = null;
                return;
            }

            if (Enum.TryParse<TaskCategory>(categoryName, true, out var cat))
            {
                // Si hace clic en la misma categoría activa, quita el filtro (toggle)
                SelectedCategoryFilter = SelectedCategoryFilter == cat ? null : cat;
            }
        }

        [RelayCommand]
        private async Task AddTaskAsync()
        {
            if (string.IsNullOrWhiteSpace(NewTitle)) return;

            var task = new TaskItem
            {
                Title = NewTitle.Trim(),
                Description = NewDescription.Trim(),
                Priority = NewPriority,
                Category = NewCategory,
                State = NewState,
                DueDate = SelectedDateFilter ?? NewDueDate,
                CreatedAt = DateTime.Now
            };

            var added = await _taskService.AddTaskAsync(task);
            Tasks.Insert(0, added);
            ApplyFilter();
            ClearForm();
            IsFormVisible = false;

            ToastService.Success(
                Loc.F("Tarea \"{0}\" creada", added.Title),
                Loc.T("Nueva tarea"));
            TaskChanged?.Invoke();
        }

        [RelayCommand]
        public async Task ToggleCompleteAsync(TaskItem task)
        {
            if (task == null) return;

            await _taskService.ToggleCompleteAsync(task.Id);
            task.IsCompleted = !task.IsCompleted;
            task.CompletedAt = task.IsCompleted ? DateTime.Now : null;

            ToastService.Success(
                task.IsCompleted
                    ? Loc.F("¡Completaste \"{0}\"! 🎉", task.Title)
                    : Loc.F("Reabriste \"{0}\"", task.Title),
                task.IsCompleted ? Loc.T("Progreso") : Loc.T("Tarea reabierta"));

            ApplyFilter();
            TaskChanged?.Invoke();
        }

        [RelayCommand]
        public void EditTask(TaskItem task)
        {
            if (task == null) return;
            SelectedTask = task;
            NewTitle = task.Title;
            NewDescription = task.Description;
            NewPriority = task.Priority;
            NewCategory = task.Category;
            NewDueDate = task.DueDate;
            IsEditing = true;
            IsFormVisible = true;
        }

        [RelayCommand]
        public async Task SaveEditAsync()
        {
            if (SelectedTask == null || string.IsNullOrWhiteSpace(NewTitle)) return;

            SelectedTask.Title = NewTitle.Trim();
            SelectedTask.Description = NewDescription.Trim();
            SelectedTask.Priority = NewPriority;
            SelectedTask.Category = NewCategory;
            SelectedTask.DueDate = NewDueDate;

            var editedTitle = SelectedTask.Title;
            await _taskService.UpdateTaskAsync(SelectedTask);
            await LoadTasksAsync();
            ClearForm();
            IsFormVisible = false;

            ToastService.Success(
                Loc.F("Cambios guardados en \"{0}\"", editedTitle),
                Loc.T("Tarea actualizada"));
            TaskChanged?.Invoke();
        }

        [RelayCommand]
        public async Task DeleteTaskAsync(TaskItem task)
        {
            if (task == null) return;

            if (!DialogService.Confirm(
                    Loc.T("Eliminar tarea"),
                    Loc.F("¿Eliminar \"{0}\"?", task.Title)))
                return;

            await _taskService.DeleteTaskAsync(task.Id);
            Tasks.Remove(task);
            ApplyFilter();
            ToastService.Info(
                Loc.F("Tarea \"{0}\" eliminada", task.Title),
                Loc.T("Eliminada"));
            TaskChanged?.Invoke();
        }

        [RelayCommand]
        public void ShowAddTask()
        {
            ClearForm();
            IsFormVisible = true;
        }

        /// <summary>Abre el formulario y crea la tarea en la columna indicada.</summary>
        [RelayCommand]
        private void ShowAddTaskForState(string stateKey)
        {
            ClearForm();
            NewState = string.Equals(stateKey, "Active", StringComparison.OrdinalIgnoreCase)
                ? State.Active
                : State.Pending;
            IsFormVisible = true;
        }

        [RelayCommand]
        private void SetViewMode(string mode)
        {
            if (!string.IsNullOrWhiteSpace(mode))
                ViewMode = mode;
        }

        [RelayCommand]
        private Task StartTaskAsync(TaskItem? task) => ChangeStateAsync(task, State.Active);

        [RelayCommand]
        private Task PauseTaskAsync(TaskItem? task) => ChangeStateAsync(task, State.Pending);

        private async Task ChangeStateAsync(TaskItem? task, State state)
        {
            if (task == null || task.State == state) return;

            await _taskService.UpdateTaskStateAsync(task.Id, state);
            task.State = state;
            ApplyFilter();

            ToastService.Success(
                Loc.F("Cambios guardados en \"{0}\"", task.Title),
                Loc.T("Tarea actualizada"));
            TaskChanged?.Invoke();
        }

        /// <summary>
        /// Mueve una tarjeta a la columna indicada al soltarla (arrastrar y soltar).
        /// La columna Completadas marca la tarea como hecha; las demás la reabren.
        /// </summary>
        public async Task MoveTaskToStateAsync(TaskItem? task, string stateKey)
        {
            if (task == null) return;

            await ChangeStateAsync(task, TaskBoardColumn.StateFor(stateKey));
        }

        [RelayCommand]
        public void CancelEdit()
        {
            ClearForm();
            IsFormVisible = false;
        }

        private void ClearForm()
        {
            NewTitle = string.Empty;
            NewDescription = string.Empty;
            NewPriority = Priority.High;
            NewCategory = TaskCategory.Health;
            NewState = State.Pending;
            NewDueDate = DateTime.Today;
            SelectedTask = null;
            IsEditing = false;
        }

        public async Task RefreshAsync() => await LoadTasksAsync();

        /// <summary>Reaplica etiquetas y vuelve a pintar la lista tras cambiar de idioma.</summary>
        public void RefreshLocalization()
        {
            foreach (var option in CategoryFilterOptions)
                option.RefreshLocalization();

            foreach (var column in BoardColumns)
                column.RefreshLocalization();

            OnPropertyChanged(nameof(CategoryFilterOptions));
            OnPropertyChanged(nameof(Priorities));
            OnPropertyChanged(nameof(Categories));

            _ = LoadTasksAsync();
        }
    }
}
