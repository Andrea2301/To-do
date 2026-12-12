using DoItNow.Localization;
using DoItNow.Services;
using DoItNow.ViewModels;
using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace DoItNow.Views
{
    /// <summary>
    /// Widget de escritorio compacto. Usa una paleta fija local (violeta claro u
    /// oscuro), tareas reales del perfil activo y se puede mover, fijar y cerrar.
    /// </summary>
    public partial class WidgetWindow : Window
    {
        private const double EdgeMargin = 18;
        private const double MinimumVisible = 80;

        private readonly SettingsService _settingsService = new();
        private readonly WidgetViewModel _viewModel;
        private readonly DispatcherTimer _clockTimer;
        private readonly DispatcherTimer _placementTimer;

        private bool _isLight;
        private bool _isPinned;
        private bool _suppressPlacementSave = true;

        public WidgetWindow()
        {
            InitializeComponent();

            _viewModel = new WidgetViewModel();
            DataContext = _viewModel;

            ReadPreferences();
            ApplyPalette();

            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            _clockTimer.Tick += (_, _) => _viewModel.RefreshClock();
            _clockTimer.Start();

            _placementTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            _placementTimer.Tick += (_, _) =>
            {
                _placementTimer.Stop();
                SavePlacement();
            };

            _viewModel.PropertyChanged += ViewModel_PropertyChanged;
            Loaded += WidgetWindow_Loaded;
            Closing += WidgetWindow_Closing;
            LocationChanged += (_, _) => QueuePlacementSave();
        }

        #region Preferencias y paleta

        private void ReadPreferences()
        {
            var themeArgument = Environment.GetCommandLineArgs().FirstOrDefault(a =>
                a.StartsWith("--widget-theme=", StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(themeArgument))
            {
                _isLight = themeArgument.EndsWith("light", StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                _isLight = string.Equals(
                    ReadSetting(SettingsService.KeyWidgetTheme, "dark"),
                    "light",
                    StringComparison.OrdinalIgnoreCase);
            }

            _isPinned = string.Equals(
                ReadSetting(SettingsService.KeyWidgetPinned, "false"),
                "true",
                StringComparison.OrdinalIgnoreCase);

            Topmost = _isPinned;
        }

        private void ApplyPalette()
        {
            WidgetPalette.Apply(Resources, _isLight);

            if (RootBorder.Effect is DropShadowEffect shadow)
            {
                var palette = _isLight ? WidgetPalette.Light : WidgetPalette.Dark;
                shadow.Color = WidgetPalette.ShadowColor(palette);
                shadow.Opacity = palette.ShadowOpacity;
            }

            SunPath.Visibility = _isLight ? Visibility.Collapsed : Visibility.Visible;
            MoonPath.Visibility = _isLight ? Visibility.Visible : Visibility.Collapsed;
            UpdatePinVisual();
        }

        private void UpdatePinVisual()
        {
            PinPath.Stroke = (Brush)Resources[_isPinned ? "WAccentBrush" : "WBtnFgBrush"];
        }

        private string ReadSetting(string key, string fallback)
        {
            try
            {
                return _settingsService.GetSettingAsync(key, fallback).GetAwaiter().GetResult();
            }
            catch
            {
                return fallback;
            }
        }

        private void SaveTheme()
        {
            _ = _settingsService.SetSettingAsync(
                SettingsService.KeyWidgetTheme,
                _isLight ? "light" : "dark",
                "Tema claro u oscuro del widget");
        }

        private void SavePinned()
        {
            _ = _settingsService.SetSettingAsync(
                SettingsService.KeyWidgetPinned,
                _isPinned ? "true" : "false",
                "Widget siempre visible");
        }

        #endregion

        #region Posición

        private void RestorePlacement()
        {
            var stored = ReadSetting(SettingsService.KeyWidgetPlacement, string.Empty);

            if (!TryParsePlacement(stored, out var left, out var top))
            {
                var work = SystemParameters.WorkArea;
                left = work.Right - Width - EdgeMargin;
                top = work.Top + 64;
            }

            var virtualLeft = SystemParameters.VirtualScreenLeft;
            var virtualTop = SystemParameters.VirtualScreenTop;
            var virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
            var virtualBottom = virtualTop + SystemParameters.VirtualScreenHeight;

            left = Math.Min(Math.Max(left, virtualLeft - Width + MinimumVisible), virtualRight - MinimumVisible);
            top = Math.Min(Math.Max(top, virtualTop), virtualBottom - MinimumVisible);

            Left = left;
            Top = top;
        }

        private static bool TryParsePlacement(string? value, out double left, out double top)
        {
            left = 0;
            top = 0;

            if (string.IsNullOrWhiteSpace(value))
                return false;

            var parts = value.Split(';');
            if (parts.Length < 2)
                return false;

            var culture = CultureInfo.InvariantCulture;
            if (!double.TryParse(parts[0], NumberStyles.Float, culture, out left) ||
                !double.TryParse(parts[1], NumberStyles.Float, culture, out top))
            {
                return false;
            }

            return !double.IsNaN(left) && !double.IsInfinity(left) &&
                   !double.IsNaN(top) && !double.IsInfinity(top);
        }

        private void QueuePlacementSave()
        {
            if (_suppressPlacementSave)
                return;

            _placementTimer.Stop();
            _placementTimer.Start();
        }

        private void SavePlacement()
        {
            if (_suppressPlacementSave)
                return;

            try
            {
                var culture = CultureInfo.InvariantCulture;
                var value = string.Join(";",
                    Left.ToString("R", culture),
                    Top.ToString("R", culture));

                _settingsService
                    .SetSettingAsync(SettingsService.KeyWidgetPlacement, value,
                        "Posición del widget de escritorio")
                    .GetAwaiter()
                    .GetResult();
            }
            catch
            {
                // Mover o cerrar el widget nunca debe fallar por persistencia.
            }
        }

        #endregion

        #region Ciclo de vida

        private async void WidgetWindow_Loaded(object sender, RoutedEventArgs e)
        {
            RestorePlacement();
            _suppressPlacementSave = false;

            try
            {
                await _viewModel.LoadAsync();
            }
            catch
            {
                // Si la base falla, el widget se queda con el estado vacío.
            }

            UpdateRing();
            UpdatePlaceholder();

            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
        }

        private void WidgetWindow_Closing(object? sender, CancelEventArgs e)
        {
            SavePlacement();

            _clockTimer.Stop();
            _placementTimer.Stop();

            _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
            _viewModel.Dispose();
        }

        private void WidgetWindow_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        }

        #endregion

        #region Acciones

        private void Topbar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed)
                return;

            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // El botón se soltó antes de empezar el arrastre.
            }
        }

        private void Theme_Click(object sender, RoutedEventArgs e)
        {
            _isLight = !_isLight;
            ApplyPalette();
            SaveTheme();
        }

        private void Pin_Click(object sender, RoutedEventArgs e)
        {
            _isPinned = !_isPinned;
            Topmost = _isPinned;
            UpdatePinVisual();
            SavePinned();
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private void OpenApp_Click(object sender, RoutedEventArgs e) =>
            (Application.Current as App)?.ShowMainWindow();

        private void OpenSettings_Click(object sender, RoutedEventArgs e)
        {
            (Application.Current as App)?.ShowMainWindow();

            if (Application.Current?.MainWindow?.DataContext is MainViewModel main)
                main.NavigateToSettingsCommand.Execute(null);
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await _viewModel.LoadAsync();
                UpdateRing();
            }
            catch
            {
                // El refresco manual no debe cerrar el widget.
            }
        }

        private async void CompleteTask_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement element ||
                element.DataContext is not WidgetTaskRow row)
            {
                return;
            }

            try
            {
                await _viewModel.CompleteTaskAsync(row);
                UpdateRing();
            }
            catch
            {
                // Un fallo puntual de escritura se corrige en el siguiente refresco.
            }
        }

        private async void AddTask_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (await _viewModel.AddTaskAsync())
                {
                    QuickAddBox.Focus();
                    UpdatePlaceholder();
                    UpdateRing();
                }
            }
            catch
            {
                // Mantiene el texto para que el usuario pueda reintentar.
            }
        }

        private async void QuickAdd_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter)
                return;

            e.Handled = true;

            try
            {
                if (await _viewModel.AddTaskAsync())
                {
                    UpdatePlaceholder();
                    UpdateRing();
                }
            }
            catch
            {
                // Mantiene el texto para que el usuario pueda reintentar.
            }
        }

        private void QuickAdd_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) =>
            UpdatePlaceholder();

        private void QuickAdd_FocusChanged(object sender, KeyboardFocusChangedEventArgs e) =>
            UpdatePlaceholder();

        #endregion

        #region Pintado

        private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(WidgetViewModel.CompletionPercentage))
                UpdateRing();
        }

        private void UpdateRing()
        {
            var percentage = Math.Clamp(_viewModel.CompletionPercentage, 0, 100);

            if (percentage >= 99.5)
            {
                RingArc.Visibility = Visibility.Collapsed;
                RingFull.Visibility = Visibility.Visible;
                return;
            }

            RingFull.Visibility = Visibility.Collapsed;

            if (percentage <= 0.1)
            {
                RingArc.Visibility = Visibility.Collapsed;
                return;
            }

            const double center = 36;
            const double radius = 31;

            var angle = percentage / 100.0 * 360.0;
            var radians = angle * Math.PI / 180.0;

            var start = new Point(center, center - radius);
            var end = new Point(
                center + radius * Math.Sin(radians),
                center - radius * Math.Cos(radians));

            var figure = new PathFigure
            {
                StartPoint = start,
                IsClosed = false,
                IsFilled = false
            };

            figure.Segments.Add(new ArcSegment(
                end,
                new Size(radius, radius),
                0,
                angle > 180,
                SweepDirection.Clockwise,
                true));

            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);

            RingArc.Data = geometry;
            RingArc.Visibility = Visibility.Visible;
        }

        private void UpdatePlaceholder()
        {
            if (QuickPlaceholder == null || QuickAddBox == null)
                return;

            var empty = string.IsNullOrEmpty(QuickAddBox.Text);
            var focused = QuickAddBox.IsKeyboardFocusWithin;

            QuickPlaceholder.Visibility = empty && !focused
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        #endregion
    }
}
