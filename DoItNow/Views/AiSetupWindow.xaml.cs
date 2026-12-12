using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;

namespace DoItNow.Views
{
    /// <summary>
    /// Guía paso a paso para conectar la IA: Groq Cloud (nube) u Ollama (local).
    /// Se abre desde el Chat o desde Configuración y no modifica ningún ajuste.
    /// </summary>
    public partial class AiSetupWindow : Window
    {
        private readonly Action? _openSettings;

        public AiSetupWindow(Action? openSettings = null)
        {
            _openSettings = openSettings;
            InitializeComponent();

            // Cuando ya estamos en Configuración no tiene sentido ofrecer otro salto.
            if (_openSettings == null)
                OpenSettingsButton.Visibility = Visibility.Collapsed;
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private void OpenSettings_Click(object sender, RoutedEventArgs e)
        {
            Close();
            _openSettings?.Invoke();
        }

        private void OpenGroq_Click(object sender, RoutedEventArgs e) =>
            OpenUrl("https://console.groq.com/keys");

        private void OpenOllama_Click(object sender, RoutedEventArgs e) =>
            OpenUrl("https://ollama.com/download");

        private void CopyCommand_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement { Tag: string command } ||
                string.IsNullOrWhiteSpace(command))
                return;

            try
            {
                Clipboard.SetText(command);
            }
            catch
            {
                // El portapapeles puede estar bloqueado por otra app; no es crítico.
            }
        }

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch
            {
                // Si no hay navegador configurado, la guía sigue siendo legible.
            }
        }
    }
}
