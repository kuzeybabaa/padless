using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Padless.Core;
using Padless.Services;
using Wpf.Ui.Controls;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxResult = System.Windows.MessageBoxResult;
using MessageBoxImage = System.Windows.MessageBoxImage;

namespace Padless.Views;

public sealed record ActionItem(PadAction Value, string Name);

public sealed class BindingRow : INotifyPropertyChanged
{
    public static IReadOnlyList<ActionItem> ActionItems { get; } =
        Enum.GetValues<PadAction>().Select(a => new ActionItem(a, PadActionInfo.Name(a))).ToList();

    public KeyBinding B { get; }
    private bool _capturing;
    private double _lastHz = 10;

    public BindingRow(KeyBinding b)
    {
        B = b;
        if (b.TurboHz > 0) _lastHz = b.TurboHz;
    }

    public bool Capturing
    {
        get => _capturing;
        set
        {
            _capturing = value;
            Notify(nameof(KeyText));
            Notify(nameof(KeyAppearance));
        }
    }

    public string KeyText => _capturing ? "Tuşa bas..." : (B.Key.Length == 0 ? "(boş)" : InputKeys.Display(B.Key));
    public ControlAppearance KeyAppearance => _capturing ? ControlAppearance.Primary : ControlAppearance.Secondary;

    public void RefreshKey() => Notify(nameof(KeyText));

    public PadAction Action
    {
        get => B.Action;
        set
        {
            B.Action = value;
            Changed();
        }
    }

    public bool Turbo
    {
        get => B.TurboHz > 0;
        set
        {
            B.TurboHz = value ? _lastHz : 0;
            Notify(nameof(TurboHz));
            Changed();
        }
    }

    public double TurboHz
    {
        get => B.TurboHz > 0 ? B.TurboHz : _lastHz;
        set
        {
            _lastHz = Math.Clamp(value, 1, 30);
            if (B.TurboHz > 0) B.TurboHz = _lastHz;
            Changed();
        }
    }

    private void Changed([CallerMemberName] string? name = null)
    {
        Notify(name);
        AppState.I.Changed();
    }

    private void Notify(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class BindingsView : UserControl
{
    private static AppState S => AppState.I;
    private bool _updating;

    public BindingsView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
        S.ProfilesChanged += () =>
        {
            if (IsLoaded) Refresh();
        };
    }

    private Profile Current => S.Settings.CurrentProfile;

    private void Refresh()
    {
        _updating = true;
        ProfileBox.ItemsSource = null;
        ProfileBox.ItemsSource = S.Settings.Profiles;
        ProfileBox.SelectedIndex = S.Settings.ActiveProfile;
        if (!NameBox.IsKeyboardFocusWithin) NameBox.Text = Current.Name;
        _updating = false;
        RefreshRows();
    }

    private void RefreshRows()
    {
        Rows.ItemsSource = Current.Bindings.Select(b => new BindingRow(b)).ToList();
        CountText.Text = $"{Current.Bindings.Count} tuş — {Current.Name}";
    }

    // ------------------------------------------------------------ satırlar
    private async void Key_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not BindingRow row) return;
        await CaptureInto(row);
    }

    private async Task CaptureInto(BindingRow row)
    {
        row.Capturing = true;
        var key = await S.CaptureKeyAsync();
        row.Capturing = false;
        if (key is null)
        {
            if (row.B.Key.Length == 0)
            {
                Current.Bindings.Remove(row.B);
                RefreshRows();
            }
            return;
        }
        row.B.Key = key;
        row.RefreshKey();
        S.Changed();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not BindingRow row) return;
        Current.Bindings.Remove(row.B);
        S.Changed();
        RefreshRows();
    }

    private async void AddBinding_Click(object sender, RoutedEventArgs e)
    {
        var b = new KeyBinding("", PadAction.Cross);
        Current.Bindings.Insert(0, b);
        RefreshRows();
        if (Rows.ItemsSource is List<BindingRow> rows && rows.Count > 0) await CaptureInto(rows[0]);
    }

    // ------------------------------------------------------------ profiller
    private void ProfileBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || ProfileBox.SelectedIndex < 0) return;
        S.Settings.ActiveProfile = ProfileBox.SelectedIndex;
        S.NotifyProfilesChanged();
    }

    private void NameBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updating) return;
        var name = NameBox.Text.Trim();
        if (name.Length == 0) return;
        var set = S.Settings;
        if (string.Equals(set.OnFootProfileName, Current.Name, StringComparison.OrdinalIgnoreCase)) set.OnFootProfileName = name;
        if (string.Equals(set.VehicleProfileName, Current.Name, StringComparison.OrdinalIgnoreCase)) set.VehicleProfileName = name;
        Current.Name = name;
        S.Changed();
        CountText.Text = $"{Current.Bindings.Count} tuş — {Current.Name}";
    }

    private void NameBox_LostFocus(object sender, RoutedEventArgs e) => S.NotifyProfilesChanged();

    private void NewProfile_Click(object sender, RoutedEventArgs e)
    {
        var p = AppSettings.DefaultOnFoot();
        p.Name = UniqueName("Yeni profil");
        S.Settings.Profiles.Add(p);
        S.Settings.ActiveProfile = S.Settings.Profiles.Count - 1;
        S.NotifyProfilesChanged();
    }

    private void CopyProfile_Click(object sender, RoutedEventArgs e)
    {
        var p = Current.Clone(UniqueName(Current.Name + " (kopya)"));
        S.Settings.Profiles.Add(p);
        S.Settings.ActiveProfile = S.Settings.Profiles.Count - 1;
        S.NotifyProfilesChanged();
    }

    private void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        if (S.Settings.Profiles.Count <= 1)
        {
            MessageBox.Show("En az bir profil kalmalı.", "Padless");
            return;
        }
        if (MessageBox.Show($"\"{Current.Name}\" profili silinsin mi?", "Padless", MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        S.Settings.Profiles.RemoveAt(S.Settings.ActiveProfile);
        S.Settings.ActiveProfile = Math.Max(0, S.Settings.ActiveProfile - 1);
        S.NotifyProfilesChanged();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (ResetButton.ContextMenu is { } m)
        {
            m.PlacementTarget = ResetButton;
            m.IsOpen = true;
        }
    }

    private void ResetOnFoot_Click(object sender, RoutedEventArgs e) => ResetTo(AppSettings.DefaultOnFoot());
    private void ResetVehicle_Click(object sender, RoutedEventArgs e) => ResetTo(AppSettings.DefaultVehicle());

    private void ResetTo(Profile def)
    {
        if (MessageBox.Show($"\"{Current.Name}\" profilinin tuşları ve mouse ayarları varsayılana dönsün mü?",
                "Padless", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        Current.Bindings = def.Bindings;
        Current.Mouse = def.Mouse;
        S.NotifyProfilesChanged();
    }

    private static string UniqueName(string baseName)
    {
        var names = S.Settings.Profiles.Select(p => p.Name).ToHashSet();
        if (!names.Contains(baseName)) return baseName;
        for (int i = 2; ; i++)
            if (!names.Contains($"{baseName} {i}")) return $"{baseName} {i}";
    }
}
