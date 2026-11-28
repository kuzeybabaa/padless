using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Padless.Core;
using Padless.Services;
using Wpf.Ui.Controls;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxResult = System.Windows.MessageBoxResult;
using MessageBoxImage = System.Windows.MessageBoxImage;
using TextChangedEventArgs = System.Windows.Controls.TextChangedEventArgs;

namespace Padless.Views;

public partial class SettingsView : UserControl
{
    private static AppState S => AppState.I;
    private static AppSettings Set => S.Settings;
    private bool _loading = true; // InitializeComponent sırasında kaydırıcı kendi min değerini yazmasın

    public SettingsView()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        _loading = true;
        ToggleKeyButton.Content = InputKeys.Display(Set.ToggleKey);
        ProfileKeyButton.Content = InputKeys.Display(Set.ProfileKey);
        TickBox.SelectedIndex = Set.TickHz switch { <= 250 => 0, <= 500 => 1, _ => 2 };
        Walk.Value = Set.WalkScale * 100;
        AccelSwitch.IsChecked = Set.DisableMouseAcceleration;
        FocusSwitch.IsChecked = Set.AutoFocusRemotePlay;
        SoundSwitch.IsChecked = Set.Sounds;
        StartupSwitch.IsChecked = Set.StartWithWindows;
        UpdateSwitch.IsChecked = Set.CheckUpdatesOnStart;
        KeywordsBox.Text = string.Join(", ", Set.RemotePlayWindowKeywords);

        CarSwitch.IsChecked = Set.AutoVehicle;
        CarKeyButton.Content = InputKeys.Display(Set.VehicleToggleKey);
        FootBox.ItemsSource = null;
        FootBox.ItemsSource = Set.Profiles;
        FootBox.SelectedIndex = Set.ProfileIndex(Set.OnFootProfileName);
        CarBox.ItemsSource = null;
        CarBox.ItemsSource = Set.Profiles;
        CarBox.SelectedIndex = Set.ProfileIndex(Set.VehicleProfileName);
        Countdown.Value = Set.CountdownSeconds;
        OverlaySwitch.IsChecked = Set.ShowOverlay;
        RequireSwitch.IsChecked = Set.RequireRemotePlay;
        EmergencyKeyButton.Content = InputKeys.Display(Set.EmergencyKey);
        ChiakiPathBox.Text = Set.ChiakiPath;
        Ps5AddressBox.Text = Set.Ps5Address;
        _loading = false;
    }

    private void Car_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Set.AutoVehicle = CarSwitch.IsChecked == true;
        if (FootBox.SelectedItem is Profile f) Set.OnFootProfileName = f.Name;
        if (CarBox.SelectedItem is Profile c) Set.VehicleProfileName = c.Name;
        S.Changed();
        S.NotifyProfilesChanged();
    }

    private async void CarKey_Click(object sender, RoutedEventArgs e) =>
        await CaptureHotkey(CarKeyButton, k => Set.VehicleToggleKey = k, () => Set.ToggleKey, allowMouse: true);

    private async void EmergencyKey_Click(object sender, RoutedEventArgs e) =>
        await CaptureHotkey(EmergencyKeyButton, k => Set.EmergencyKey = k, () => Set.ToggleKey);

    private void Countdown_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        Set.CountdownSeconds = (int)Math.Round(Countdown.Value);
        S.Changed();
    }

    private void ChiakiPath_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        Set.ChiakiPath = ChiakiPathBox.Text.Trim().Trim('"');
        S.Changed();
    }

    private void Ps5Address_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        Set.Ps5Address = Ps5AddressBox.Text.Trim();
        S.Changed();
    }

    private void BrowseChiaki_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "chiaki-ng|chiaki*.exe|Programlar|*.exe" };
        if (dlg.ShowDialog() == true) ChiakiPathBox.Text = dlg.FileName;
    }

    private async void ToggleKey_Click(object sender, RoutedEventArgs e) =>
        await CaptureHotkey(ToggleKeyButton, k => Set.ToggleKey = k, () => Set.ProfileKey);

    private async void ProfileKey_Click(object sender, RoutedEventArgs e) =>
        await CaptureHotkey(ProfileKeyButton, k => Set.ProfileKey = k, () => Set.ToggleKey);

    private async Task CaptureHotkey(Wpf.Ui.Controls.Button button, Action<string> assign, Func<string> other,
        bool allowMouse = false)
    {
        button.Content = "Tuşa bas...";
        button.Appearance = ControlAppearance.Primary;
        var key = await S.CaptureKeyAsync();
        button.Appearance = ControlAppearance.Secondary;
        if (key is not null)
        {
            if (key == other())
                MessageBox.Show("Bu tuş zaten diğer kısayolda kullanılıyor.", "Padless");
            else if (!allowMouse && key is InputKeys.LMB or InputKeys.RMB)
                MessageBox.Show("Sol/sağ tık kısayol olamaz, yoksa PC'de tıklayamazsın.", "Padless");
            else
            {
                assign(key);
                S.Changed();
                S.NotifyProfilesChanged();
            }
        }
        Load();
    }

    private void TickBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || TickBox.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        Set.TickHz = int.Parse(tag);
        S.Changed();
    }

    private void Walk_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        Set.WalkScale = Math.Round(Walk.Value) / 100.0;
        S.Changed();
    }

    private void Switch_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Set.DisableMouseAcceleration = AccelSwitch.IsChecked == true;
        Set.AutoFocusRemotePlay = FocusSwitch.IsChecked == true;
        Set.Sounds = SoundSwitch.IsChecked == true;
        Set.CheckUpdatesOnStart = UpdateSwitch.IsChecked == true;
        Set.ShowOverlay = OverlaySwitch.IsChecked == true;
        Set.RequireRemotePlay = RequireSwitch.IsChecked == true;
        bool startup = StartupSwitch.IsChecked == true;
        if (startup != Set.StartWithWindows)
        {
            Set.StartWithWindows = startup;
            StartupRegistration.Apply(startup);
        }
        S.Changed();
    }

    private void KeywordsBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        Set.RemotePlayWindowKeywords = KeywordsBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        S.Changed();
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { FileName = "padless-ayarlar.json", Filter = "Padless ayarları|*.json" };
        if (dlg.ShowDialog() == true) File.WriteAllText(dlg.FileName, Set.ToJson());
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Padless ayarları|*.json" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            Set.ReplaceWith(AppSettings.FromJson(File.ReadAllText(dlg.FileName)));
            StartupRegistration.Apply(Set.StartWithWindows);
            S.NotifyProfilesChanged();
            Load();
            MessageBox.Show("Ayarlar içe aktarıldı.", "Padless");
        }
        catch (Exception ex)
        {
            MessageBox.Show("Dosya okunamadı: " + ex.Message, "Padless");
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(SettingsStore.Dir);
        Process.Start(new ProcessStartInfo(SettingsStore.Dir) { UseShellExecute = true });
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Tüm tuşlar, profiller ve ayarlar varsayılana dönsün mü? Bu geri alınamaz.", "Padless",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        Set.ReplaceWith(new AppSettings());
        StartupRegistration.Apply(false);
        S.NotifyProfilesChanged();
        Load();
    }
}
