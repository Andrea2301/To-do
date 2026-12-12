using System.Windows;
using System.Windows.Controls;

namespace DoItNow.Views
{
    public partial class SettingsView : UserControl
    {
        public SettingsView()
        {
            InitializeComponent();
        }

        /// <summary>Abre la guía de IA; desde aquí no se ofrece saltar a Configuración.</summary>
        private void OpenAiGuide_Click(object sender, RoutedEventArgs e)
        {
            var guide = new AiSetupWindow
            {
                Owner = Window.GetWindow(this)
            };
            guide.ShowDialog();
        }
    }
}
