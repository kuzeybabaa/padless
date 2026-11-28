using System.Windows;
using System.Windows.Controls;
using Padless.Services;

namespace Padless.Views;

public partial class HelpView : UserControl
{
    public HelpView() => InitializeComponent();

    private void Chiaki_Click(object sender, RoutedEventArgs e) =>
        Updater.OpenUrl("https://github.com/streetpea/chiaki-ng/releases/latest");
}
