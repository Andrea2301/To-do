using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DoItNow.ViewModels;

namespace DoItNow.Views
{
    public partial class AiChatView : UserControl
    {
        public AiChatView()
        {
            InitializeComponent();
        }

        private void MessageInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && !Keyboard.IsKeyDown(Key.LeftShift) && !Keyboard.IsKeyDown(Key.RightShift))
            {
                e.Handled = true;
                if (DataContext is AiChatViewModel vm)
                {
                    _ = vm.SendMessageAsync();
                }
            }
        }

        /// <summary>Abre la guía de configuración de la IA reutilizando la ventana principal.</summary>
        private void OpenGuide_Click(object sender, RoutedEventArgs e)
        {
            var owner = Window.GetWindow(this);
            var main = owner?.DataContext as MainViewModel;
            Action? openSettings = main is null ? null : main.OpenSettingsFromGuide;

            var guide = new AiSetupWindow(openSettings)
            {
                Owner = owner
            };
            guide.ShowDialog();
        }

        private void DismissBanner_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is AiChatViewModel vm)
                vm.DismissSetupBanner();
        }
    }
}
