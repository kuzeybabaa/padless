using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Padless.Core;
using Padless.Services;
using Padless.UI;

namespace Padless.Views;

public partial class SettingsView : UserControl
{
    private static AppState S => AppState.I;
    private static AppSettings Set => S.Settings;
    private bool _loading = true; // InitializeComponent sırasında kaydırıcılar kendi min değerini yazmasın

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
        EmergencyKeyButton.Content = InputKeys.Display(Set.EmergencyKey);
        Countdown.Value = Set.CountdownSeconds;
        CountdownText.Text = $"{Set.CountdownSeconds} sn";
        OverlaySwitch.IsChecked = Set.ShowOverlay;
        RequireSwitch.IsChecked = Set.RequireRemotePlay;
        FocusSwitch.IsChecked = Set.AutoFocusRemotePlay;
        SoundSwitch.IsChecked = Set.Sounds;
        TickBox.SelectedIndex = Set.TickHz switch { <= 250 => 0, <= 500 => 1, _ => 2 };
        Walk.Value = Set.WalkScale * 100;
        WalkText.Text = $"%{Set.WalkScale * 100:0}";
        AccelSwitch.IsChecked = Set.DisableMouseAcceleration;
        ChiakiPathBox.Text = Set.ChiakiPath;
        ViewHdmi.IsChecked = Set.HideChiaki;
        ViewPc.IsChecked = !Set.HideChiaki;
        FullscreenSwitch.IsChecked = Set.ChiakiFullscreen;
        FullscreenSwitch.IsEnabled = !Set.HideChiaki;
        Ps5AddressBox.Text = Set.Ps5Address;
        KeywordsBox.Text = string.Join(", ", Set.RemotePlayWindowKeywords);
        StartupSwitch.IsChecked = Set.StartWithWindows;
        UpdateSwitch.IsChecked = Set.CheckUpdatesOnStart;
        _loading = false;
    }

    private void Saved() => S.Changed();

    // ------------------------------------------------------------------ kısayollar
    private async void ToggleKey_Click(object sender, RoutedEventArgs e) =>
        await CaptureHotkey(ToggleKeyButton, k => Set.ToggleKey = k, () => [Set.ProfileKey, Set.EmergencyKey]);

    private async void ProfileKey_Click(object sender, RoutedEventArgs e) =>
        await CaptureHotkey(ProfileKeyButton, k => Set.ProfileKey = k, () => [Set.ToggleKey, Set.EmergencyKey]);

    private async void EmergencyKey_Click(object sender, RoutedEventArgs e) =>
        await CaptureHotkey(EmergencyKeyButton, k => Set.EmergencyKey = k, () => [Set.ToggleKey]);

    private async Task CaptureHotkey(Button button, Action<string> assign, Func<string[]> others)
    {
        button.Content = "Bir tuşa bas…";
        button.Style = (Style)FindResource("Btn.Primary");
        Ui.SetIcon(button, Wpf.Ui.Controls.SymbolRegular.Keyboard24);
        var key = await S.CaptureKeyAsync();
        button.Style = (Style)FindResource("KeyButton");
        if (key is not null)
        {
            if (others().Contains(key))
                Toasts.Show("Bu tuş zaten kullanılıyor", "Başka bir kısayola atanmış.", ToastKind.Warning);
            else if (key is InputKeys.LMB or InputKeys.RMB)
                Toasts.Show("Sol/sağ tık kısayol olamaz", "Yoksa PC'de tıklayamazsın.", ToastKind.Warning);
            else
            {
                assign(key);
                S.NotifyProfilesChanged();
                Toasts.Show("Kısayol kaydedildi", InputKeys.Display(key), ToastKind.Success, 2000);
            }
        }
        Load();
    }

    // ------------------------------------------------------------------ değerler
    private void View_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Set.HideChiaki = ViewHdmi.IsChecked == true;
        FullscreenSwitch.IsEnabled = !Set.HideChiaki;
        S.NotifyProfilesChanged();
        Toasts.Show(Set.HideChiaki ? "Görüntü: monitörde (HDMI)" : "Görüntü: PC'de (chiaki-ng)",
            Set.HideChiaki ? "chiaki-ng arka planda gizli çalışır." : "Alt+Tab ile PC'ye geç, oyuna dönünce otomatik devam.", ToastKind.Success, 2600);
    }

    private void Countdown_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        Set.CountdownSeconds = (int)Math.Round(Countdown.Value);
        CountdownText.Text = $"{Set.CountdownSeconds} sn";
        Saved();
    }

    private void TickBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || TickBox.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        Set.TickHz = int.Parse(tag);
        Saved();
    }

    private void Walk_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        Set.WalkScale = Math.Round(Walk.Value) / 100.0;
        WalkText.Text = $"%{Set.WalkScale * 100:0}";
        Saved();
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
        Set.ChiakiFullscreen = FullscreenSwitch.IsChecked == true;
        bool startup = StartupSwitch.IsChecked == true;
        if (startup != Set.StartWithWindows)
        {
            Set.StartWithWindows = startup;
            StartupRegistration.Apply(startup);
        }
        Saved();
    }

    private void ChiakiPath_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        Set.ChiakiPath = ChiakiPathBox.Text.Trim().Trim('"');
        Saved();
    }

    private void Ps5Address_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        Set.Ps5Address = Ps5AddressBox.Text.Trim();
        Saved();
    }

    private void KeywordsBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        Set.RemotePlayWindowKeywords = KeywordsBox.Text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        Saved();
    }

    private void BrowseChiaki_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "chiaki-ng|chiaki*.exe|Programlar|*.exe" };
        if (dlg.ShowDialog() == true) ChiakiPathBox.Text = dlg.FileName;
    }

    private void GoProfiles_Click(object sender, RoutedEventArgs e) =>
        (Window.GetWindow(this) as MainWindow)?.Navigate("profiles");

    // ------------------------------------------------------------------ yedek
    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { FileName = "padless-ayarlar.json", Filter = "Padless ayarları|*.json" };
        if (dlg.ShowDialog() != true) return;
        File.WriteAllText(dlg.FileName, Set.ToJson());
        Toasts.Show("Ayarlar dışa aktarıldı", Path.GetFileName(dlg.FileName), ToastKind.Success);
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
            Toasts.Show("Ayarlar içe aktarıldı", $"{Set.Profiles.Count} profil yüklendi.", ToastKind.Success);
        }
        catch (Exception ex)
        {
            Toasts.Show("Dosya okunamadı", ex.Message, ToastKind.Error);
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(SettingsStore.Dir);
        Process.Start(new ProcessStartInfo(SettingsStore.Dir) { UseShellExecute = true });
    }

    private async void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        if (!await Modal.ConfirmAsync("Her şey sıfırlansın mı?",
                "Tüm profiller, tuş atamaları ve ayarlar varsayılana döner. Bu işlem geri alınamaz.", "Sıfırla", danger: true)) return;
        Set.ReplaceWith(new AppSettings());
        StartupRegistration.Apply(false);
        S.NotifyProfilesChanged();
        Load();
        Toasts.Show("Varsayılanlar yüklendi", null, ToastKind.Success);
    }
}
