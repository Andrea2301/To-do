using CommunityToolkit.Mvvm.ComponentModel;
using DoItNow.Localization;
using DoItNow.Models;
using System.Collections.ObjectModel;

namespace DoItNow.ViewModels
{
    /// <summary>
    /// Columna del tablero de tareas. Agrupa por estado efectivo:
    /// Pendientes, En curso y Completadas.
    /// </summary>
    public sealed partial class TaskBoardColumn : ObservableObject
    {
        public TaskBoardColumn(string stateKey, string titleKey, bool canAdd)
        {
            StateKey = stateKey;
            TitleKey = titleKey;
            CanAdd = canAdd;
        }

        /// <summary>Clave estable: Pending, Active o Completed.</summary>
        public string StateKey { get; }

        /// <summary>Texto en español que se traduce al mostrarse.</summary>
        public string TitleKey { get; }

        /// <summary>Las tareas completadas no admiten el botón de añadir.</summary>
        public bool CanAdd { get; }

        /// <summary>Resalta la columna mientras se arrastra una tarjeta encima.</summary>
        [ObservableProperty] private bool _isDropTarget;

        public string Title => Loc.T(TitleKey);

        public ObservableCollection<TaskItem> Tasks { get; } = new();

        public int Count => Tasks.Count;

        public void RefreshCount()
        {
            OnPropertyChanged(nameof(Count));
        }

        public void RefreshLocalization()
        {
            OnPropertyChanged(nameof(Title));
        }

        /// <summary>
        /// Estado efectivo para el tablero. El estado Overdue se agrupa con
        /// Pendientes y se muestra como insignia en la tarjeta.
        /// </summary>
        public static string GroupKeyFor(TaskItem task)
        {
            if (task.IsCompleted || task.State == State.Completed) return "Completed";
            if (task.State == State.Active) return "Active";
            return "Pending";
        }

        /// <summary>Estado destino al soltar una tarjeta en una columna.</summary>
        public static State StateFor(string stateKey) => stateKey switch
        {
            "Completed" => State.Completed,
            "Active" => State.Active,
            _ => State.Pending
        };
    }
}
