using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Padless.Core;
using Padless.Services;
using Padless.UI;
using Wpf.Ui.Controls;
using TextBlock = System.Windows.Controls.TextBlock;

namespace Padless.Views;

public partial class ProfilesView : UserControl
{
    private static AppState S => AppState.I;
    private static AppSettings Set => S.Settings;
    private bool _loading;

    public ProfilesView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
        S.ProfilesChanged += () =>
        {
            if (IsLoaded) Refresh();
        };
    }

    private void Refresh()
    {
        _loading = true;
        int active = Set.ActiveProfile;
        Cards.ItemsSource = Set.Profiles.Select((p, i) =>
        {
            bool isActive = i == active;
            string role = Set.AutoVehicle && Eq(p.Name, Set.OnFootProfileName) ? "YAYA · OTOMATİK"
                : Set.AutoVehicle && Eq(p.Name, Set.VehicleProfileName) ? "ARAÇ · OTOMATİK" : "";
            return new
            {
                P = p,
                GameUpper = p.Game.ToUpperInvariant(),
                KeyCount = $"{p.Bindings.Select(b => b.Key).Distinct().Count()} tuş",
                Sens = $"X {p.Mouse.Sensitivity:0.00} · Y {p.Mouse.Sensitivity * p.Mouse.YMultiplier:0.00}",
                Role = role,
                RoleVisibility = role.Length > 0 ? Visibility.Visible : Visibility.Collapsed,
                ActiveVisibility = isActive ? Visibility.Visible : Visibility.Collapsed,
                ActivateVisibility = isActive ? Visibility.Collapsed : Visibility.Visible,
                Border = (Brush)FindResource(isActive ? "B.AccentBorder" : "B.Border"),
            };
        }).ToList();

        Feature.Visibility = Set.Profiles.Any(p => p.Game == "GTA 6") ? Visibility.Visible : Visibility.Collapsed;

        AutoSwitch.IsChecked = Set.AutoVehicle;
        CarKeyButton.Content = InputKeys.Display(Set.VehicleToggleKey);
        FootBox.ItemsSource = null;
        FootBox.ItemsSource = Set.Profiles;
        FootBox.SelectedIndex = Set.ProfileIndex(Set.OnFootProfileName);
        CarBox.ItemsSource = null;
        CarBox.ItemsSource = Set.Profiles;
        CarBox.SelectedIndex = Set.ProfileIndex(Set.VehicleProfileName);
        _loading = false;
    }

    private static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static Profile? Of(object sender) => (sender as FrameworkElement)?.Tag as Profile;

    private void Activate(Profile p)
    {
        Set.ActiveProfile = Set.Profiles.IndexOf(p);
        S.NotifyProfilesChanged();
        Toasts.Show($"Profil etkin: {p.Name}", p.Game, ToastKind.Success, 2200);
    }

    private void Activate_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is { } p) Activate(p);
    }

    private void Keys_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is not { } p) return;
        Set.ActiveProfile = Set.Profiles.IndexOf(p);
        S.NotifyProfilesChanged();
        (Window.GetWindow(this) as MainWindow)?.OpenMapping();
    }

    private void FeatureFoot_Click(object sender, RoutedEventArgs e)
    {
        int i = Set.ProfileIndex(Set.OnFootProfileName);
        if (i < 0) i = Set.Profiles.FindIndex(p => p.Game == "GTA 6");
        if (i >= 0) Activate(Set.Profiles[i]);
    }

    private void FeatureCar_Click(object sender, RoutedEventArgs e)
    {
        int i = Set.ProfileIndex(Set.VehicleProfileName);
        if (i >= 0) Activate(Set.Profiles[i]);
        else Toasts.Show("Araç profili bulunamadı", "Aşağıdaki 'Otomatik araç algılama' kartından seç.", ToastKind.Warning);
    }

    // ------------------------------------------------------------------ düzenleme penceresi
    private sealed record EditForm(FrameworkElement Body, Func<string> Name, Func<string> Game, Func<string> Cover, Func<string> Base);

    private EditForm BuildForm(Profile? p, bool withBase)
    {
        var name = new Wpf.Ui.Controls.TextBox { Text = p?.Name ?? "", PlaceholderText = "Profil adı", Margin = new Thickness(0, 6, 0, 14) };
        var game = new Wpf.Ui.Controls.TextBox { Text = p?.Game ?? "GTA 6", PlaceholderText = "Oyun adı", Margin = new Thickness(0, 6, 0, 14) };
        var covers = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        string chosen = p?.Cover is { Length: > 0 } c ? c : "aurora";
        foreach (var preset in Profile.Covers)
        {
            var rb = new RadioButton
            {
                GroupName = "cover",
                IsChecked = preset == chosen,
                Tag = preset,
                ToolTip = CoverArt.DisplayName(preset),
                Style = (Style)FindResource("Chip"),
                Padding = new Thickness(3),
                Content = new CoverArt { Preset = preset, Width = 58, Height = 36, CornerRadius = 6 },
            };
            rb.Checked += (_, _) => chosen = preset;
            covers.Children.Add(rb);
        }
        var body = new StackPanel();
        body.Children.Add(Label("PROFİL ADI"));
        body.Children.Add(name);
        body.Children.Add(Label("OYUN"));
        body.Children.Add(game);
        body.Children.Add(Label("KAPAK"));
        body.Children.Add(covers);
        string baseChoice = "foot";
        if (withBase)
        {
            body.Children.Add(Label("BAŞLANGIÇ TUŞLARI", 16));
            var bases = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (var (key, text) in new[] { ("foot", "Yaya (GTA)"), ("car", "Araç (GTA)"), ("empty", "Boş") })
            {
                var rb = new RadioButton { GroupName = "base", Content = text, IsChecked = key == "foot", Style = (Style)FindResource("Chip") };
                rb.Checked += (_, _) => baseChoice = key;
                bases.Children.Add(rb);
            }
            body.Children.Add(bases);
        }
        return new EditForm(body, () => name.Text.Trim(), () => game.Text.Trim(), () => chosen, () => baseChoice);
    }

    private TextBlock Label(string text, double top = 0) =>
        new() { Text = text, Style = (Style)FindResource("T.Overline"), Margin = new Thickness(0, top, 0, 0) };

    private async void New_Click(object sender, RoutedEventArgs e)
    {
        var f = BuildForm(null, true);
        if (!await Modal.ShowAsync("Yeni profil", f.Body, "Oluştur")) return;
        var p = f.Base() switch
        {
            "car" => AppSettings.DefaultVehicle(),
            "empty" => new Profile { Mouse = new MouseSettings() },
            _ => AppSettings.DefaultOnFoot(),
        };
        p.Name = Unique(f.Name().Length > 0 ? f.Name() : "Yeni profil");
        p.Game = f.Game().Length > 0 ? f.Game() : "Genel";
        p.Cover = f.Cover();
        Set.Profiles.Add(p);
        Set.ActiveProfile = Set.Profiles.Count - 1;
        S.NotifyProfilesChanged();
        Toasts.Show("Profil oluşturuldu", p.Name, ToastKind.Success);
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is not { } p) return;
        var f = BuildForm(p, false);
        if (!await Modal.ShowAsync("Profili düzenle", f.Body, "Kaydet")) return;
        var newName = f.Name();
        if (newName.Length > 0 && newName != p.Name)
        {
            newName = Unique(newName, p);
            if (Eq(Set.OnFootProfileName, p.Name)) Set.OnFootProfileName = newName;
            if (Eq(Set.VehicleProfileName, p.Name)) Set.VehicleProfileName = newName;
            p.Name = newName;
        }
        if (f.Game().Length > 0) p.Game = f.Game();
        p.Cover = f.Cover();
        S.NotifyProfilesChanged();
        Toasts.Show("Profil güncellendi", p.Name, ToastKind.Success, 2200);
    }

    private void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is not { } p) return;
        var copy = p.Clone(Unique(p.Name + " (kopya)"));
        Set.Profiles.Insert(Set.Profiles.IndexOf(p) + 1, copy);
        if (Set.ActiveProfile > Set.Profiles.IndexOf(p)) Set.ActiveProfile++;
        S.NotifyProfilesChanged();
        Toasts.Show("Profil çoğaltıldı", copy.Name, ToastKind.Success, 2200);
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Of(sender) is not { } p) return;
        if (Set.Profiles.Count <= 1)
        {
            Toasts.Show("Son profil silinemez", "En az bir profil kalmalı.", ToastKind.Warning);
            return;
        }
        if (!await Modal.ConfirmAsync("Profil silinsin mi?",
                $"\"{p.Name}\" profili ve tüm tuş atamaları kalıcı olarak silinecek.", "Sil", danger: true)) return;
        int idx = Set.Profiles.IndexOf(p);
        var current = Set.CurrentProfile;
        Set.Profiles.RemoveAt(idx);
        Set.ActiveProfile = current == p ? Math.Max(0, idx - 1) : Set.Profiles.IndexOf(current);
        S.NotifyProfilesChanged();
        Toasts.Show("Profil silindi", p.Name, ToastKind.Info, 2200);
    }

    private static string Unique(string baseName, Profile? except = null)
    {
        var names = Set.Profiles.Where(x => x != except).Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!names.Contains(baseName)) return baseName;
        for (int i = 2; ; i++)
            if (!names.Contains($"{baseName} {i}")) return $"{baseName} {i}";
    }

    // ------------------------------------------------------------------ otomatik geçiş
    private void Auto_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Set.AutoVehicle = AutoSwitch.IsChecked == true;
        if (FootBox.SelectedItem is Profile f) Set.OnFootProfileName = f.Name;
        if (CarBox.SelectedItem is Profile c) Set.VehicleProfileName = c.Name;
        S.NotifyProfilesChanged();
    }

    private async void CarKey_Click(object sender, RoutedEventArgs e)
    {
        CarKeyButton.Content = "Bir tuşa bas…";
        CarKeyButton.Style = (Style)FindResource("Btn.Primary");
        var key = await S.CaptureKeyAsync();
        CarKeyButton.Style = (Style)FindResource("Btn.Secondary");
        if (key is not null && key != Set.ToggleKey)
        {
            Set.VehicleToggleKey = key;
            S.NotifyProfilesChanged();
        }
        Refresh();
    }
}
