using DoItNow.Localization;
using DoItNow.Models;
using DoItNow.Services;
using DoItNow.Views;
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace DoItNow
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private readonly ProfileService _profileService = new();
        private WidgetWindow? _widget;
        private string[] _startupArgs = Array.Empty<string>();

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            _startupArgs = e.Args;
            ApplyStartupLanguage(e.Args);
            ApplyStartupTheme(e.Args);

            // Evita que la app se cierre sola ante excepciones en el hilo principal / UI
            DispatcherUnhandledException += App_DispatcherUnhandledException;

            // Atrapa excepciones no controladas en el AppDomain
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

            // Atrapa excepciones no observadas en tareas en segundo plano (Tasks)
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;

            // --profile=<nombre> entra directo cuando el perfil no tiene contraseña
            // (útil para capturas y demos reproducibles). Si la tiene, se abre su
            // pantalla de desbloqueo ya seleccionada.
            var profileName = ReadProfileArgument(e.Args);
            if (!string.IsNullOrWhiteSpace(profileName))
            {
                var profile = _profileService.FindByName(profileName);
                if (profile != null && !profile.HasPassword)
                {
                    _profileService.MarkLogin(profile);
                    StartSession(profile, e.Args);
                    return;
                }

                ShowLogin(profile);
                return;
            }

            ShowLogin();
        }

        /// <summary>
        /// Aplica el idioma antes de crear la primera ventana. Prioridad:
        /// <c>--lang=</c> &gt; idioma global guardado en profiles.json &gt; español.
        /// </summary>
        private static void ApplyStartupLanguage(string[] args)
        {
            try
            {
                var forced = args.FirstOrDefault(a =>
                    a.StartsWith("--lang=", StringComparison.OrdinalIgnoreCase));

                if (!string.IsNullOrWhiteSpace(forced))
                {
                    LocalizationService.Instance.SetLanguage(forced.Substring("--lang=".Length).Trim());
                    return;
                }

                LocalizationService.Instance.SetLanguage(new ProfileService().GetLanguage());
            }
            catch
            {
                // Si falla, se queda el español por defecto.
            }
        }

        /// <summary>
        /// Aplica el tema antes de crear la primera ventana para evitar el "flash"
        /// de tema claro. Antes de iniciar sesión no se toca la base de datos: solo
        /// el argumento o appsettings.json (el tema guardado es por perfil).
        /// Prioridad: --theme &gt; appsettings.json &gt; tema claro.
        /// </summary>
        private static void ApplyStartupTheme(string[] args)
        {
            try
            {
                var forced = ThemeService.ReadThemeArgument(args);
                if (!string.IsNullOrWhiteSpace(forced))
                {
                    ThemeService.StartupOverride = forced;
                    ThemeService.ApplyStartupOverride();
                    return;
                }

                var stored = SettingsService.ReadSettingFromFile(SettingsService.KeyTheme);

                ThemeService.Apply(
                    string.IsNullOrWhiteSpace(stored) ? ThemeService.DefaultId : stored);
            }
            catch
            {
                // Si algo falla, el tema claro cargado por App.xaml sigue siendo válido.
            }
        }

        /// <summary>
        /// Aplica el tema guardado en la base del perfil recién abierto. Un
        /// <c>--theme=</c> explícito siempre manda sobre lo guardado.
        /// </summary>
        private static void ApplyProfileTheme(string[] args)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(ThemeService.ReadThemeArgument(args)))
                    return;

                var stored = new SettingsService()
                    .GetSettingAsync(SettingsService.KeyTheme, string.Empty)
                    .GetAwaiter()
                    .GetResult();

                if (!string.IsNullOrWhiteSpace(stored))
                    ThemeService.Apply(stored);
            }
            catch
            {
                // El tema resuelto al arrancar sigue siendo válido.
            }
        }

        /// <summary>
        /// Abre la pantalla de perfiles. Si el usuario la cierra sin entrar,
        /// la aplicación termina (ShutdownMode = OnLastWindowClose).
        /// </summary>
        public void ShowLogin(AppProfile? preferredProfile = null)
        {
            var login = new LoginWindow(preferredProfile);
            MainWindow = login;
            login.Show();
        }

        /// <summary>
        /// Fija la sesión activa, aplica el tema del perfil y abre la ventana
        /// principal. La llama <see cref="LoginWindow"/> tras verificar la contraseña.
        /// </summary>
        public void StartSession(AppProfile profile, string[]? args = null)
        {
            AppSession.SignIn(profile, _profileService.GetDatabasePath(profile));
            ApplyProfileTheme(args ?? _startupArgs);

            var main = new MainWindow();
            MainWindow = main;
            main.Show();

            var effectiveArgs = args ?? _startupArgs;
            if (effectiveArgs.Any(a => a.Equals("--widget", StringComparison.OrdinalIgnoreCase)))
                OpenWidget();
        }

        /// <summary>
        /// Abre el widget de escritorio una sola vez. Si ya está abierto, lo trae
        /// al frente en lugar de crear otra ventana.
        /// </summary>
        public void OpenWidget()
        {
            if (_widget != null)
            {
                if (!_widget.IsVisible)
                    _widget.Show();

                _widget.Activate();
                return;
            }

            var widget = new WidgetWindow();
            _widget = widget;
            widget.Closed += (_, _) =>
            {
                if (ReferenceEquals(_widget, widget))
                    _widget = null;
            };

            widget.Show();
        }

        public void CloseWidget()
        {
            var widget = _widget;
            _widget = null;
            widget?.Close();
        }

        /// <summary>Restaura y activa la ventana principal (desde el widget).</summary>
        public void ShowMainWindow()
        {
            if (MainWindow is not DoItNow.MainWindow main)
                return;

            if (main.WindowState == WindowState.Minimized)
                main.WindowState = WindowState.Normal;

            main.Show();
            main.Activate();
            main.Focus();
        }

        /// <summary>
        /// Cierra la sesión actual y vuelve a la pantalla de perfiles. La ventana
        /// principal se cierra antes de limpiar la sesión para que guarde su
        /// geometría en la base del perfil (no en la ruta antigua).
        /// </summary>
        public void SignOut()
        {
            CloseWidget();

            var previous = MainWindow;

            var login = new LoginWindow();
            MainWindow = login;
            login.Show();

            previous?.Close();
            AppSession.SignOut();
        }

        /// <summary>Lee --profile=&lt;nombre&gt; de los argumentos de línea de comandos.</summary>
        private static string? ReadProfileArgument(string[] args)
        {
            var arg = args.FirstOrDefault(a =>
                a.StartsWith("--profile=", StringComparison.OrdinalIgnoreCase));

            if (string.IsNullOrWhiteSpace(arg)) return null;

            var value = arg.Substring("--profile=".Length).Trim();
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            LogException("DispatcherUnhandledException", e.Exception);
            
            var msg = $"{e.Exception.Message}\n\n" +
                      $"{Loc.T("Método:")} {e.Exception.TargetSite}\n\n" +
                      $"{Loc.T("Pila de llamadas:")}\n{e.Exception.StackTrace}";

            MessageBox.Show(msg, Loc.T("DoItNow - Error Detectado"), MessageBoxButton.OK, MessageBoxImage.Warning);
            
            // Marca como manejado para evitar que el proceso finalice abruptamente
            e.Handled = true;
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
            {
                LogException("AppDomain.CurrentDomain.UnhandledException", ex);
            }
        }

        private void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            LogException("TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        }

        private static void LogException(string source, Exception ex)
        {
            try
            {
                var logFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_error.txt");
                File.AppendAllText(logFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{source}]\n{ex}\n----------------------------------------\n\n");
            }
            catch { }
        }
    }
}
