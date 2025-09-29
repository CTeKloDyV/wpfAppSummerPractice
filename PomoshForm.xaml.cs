using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Navigation;

namespace AvioCore
{
    public partial class PomoshForm : UserControl
    {
        public PomoshForm()
        {
            InitializeComponent();
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            // открываем ссылку в браузере или почтовом клиенте
            Process.Start(new ProcessStartInfo
            {
                FileName = e.Uri.AbsoluteUri,
                UseShellExecute = true
            });
            e.Handled = true;
        }
    }
}
