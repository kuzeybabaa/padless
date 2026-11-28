using System.Windows;
using System.Windows.Controls;
using Padless.Core;
using Padless.Services;

namespace Padless.Views;

public partial class HelpView : UserControl
{
    public HelpView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            var s = AppState.I.Settings;
            ToggleKeyText.Text = InputKeys.Display(s.ToggleKey);
            ProfileKeyText.Text = InputKeys.Display(s.ProfileKey);
            EmergencyKeyText.Text = InputKeys.Display(s.EmergencyKey);
        };
    }

    private void Chiaki_Click(object sender, RoutedEventArgs e) => Updater.OpenUrl(Chiaki.ReleasesUrl);
}
