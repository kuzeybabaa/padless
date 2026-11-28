using System.Windows;
using System.Windows.Controls;
using Padless.Services;
using MessageBox = System.Windows.MessageBox;

namespace Padless.Views;

public partial class UpdateView : UserControl
{
    private static AppState S => AppState.I;
    private CancellationTokenSource? _cts;

    public UpdateView()
    {
        InitializeComponent();
        CurrentText.Text = Updater.CurrentText;
        Loaded += (_, _) => Show();
        S.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.Latest) && IsLoaded) Show();
        };
    }

    private void Show()
    {
        var l = S.Latest;
        if (l is null)
        {
            InstallButton.Visibility = Visibility.Collapsed;
            NotesPanel.Visibility = Visibility.Collapsed;
            return;
        }
        if (S.UpdateAvailable)
        {
            StatusText.Text = $"Yeni sürüm hazır: {l.Tag} ({l.AssetSize / 1024.0 / 1024.0:0.0} MB)";
            InstallButton.Visibility = Visibility.Visible;
        }
        else
        {
            StatusText.Text = $"Padless güncel. Son sürüm: {l.Tag}";
            InstallButton.Visibility = Visibility.Collapsed;
        }
        NotesTitle.Text = string.IsNullOrWhiteSpace(l.Name) ? $"{l.Tag} yenilikleri" : l.Name;
        NotesText.Text = string.IsNullOrWhiteSpace(l.Notes) ? "Not yok." : l.Notes.Replace("\r", "");
        NotesPanel.Visibility = Visibility.Visible;
    }

    private async void Check_Click(object sender, RoutedEventArgs e)
    {
        CheckButton.IsEnabled = false;
        StatusText.Text = "Denetleniyor...";
        try
        {
            S.Latest = await Updater.GetLatestAsync();
            if (S.Latest is null) StatusText.Text = "GitHub'da henüz yayınlanmış bir sürüm yok.";
            Show();
        }
        catch (Exception ex)
        {
            StatusText.Text = "Denetlenemedi: " + ex.Message;
        }
        finally
        {
            CheckButton.IsEnabled = true;
        }
    }

    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (S.Latest is not { } l) return;
        if (S.IsActive) S.Engine.SetActive(false);
        InstallButton.IsEnabled = CheckButton.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        Progress.Value = 0;
        StatusText.Text = "İndiriliyor...";
        _cts = new CancellationTokenSource();
        try
        {
            var path = await Updater.DownloadAsync(l, new Progress<double>(p => Progress.Value = p), _cts.Token);
            StatusText.Text = "Kuruluyor... Padless birazdan yeniden açılacak.";
            Updater.LaunchInstaller(path);
            await Task.Delay(500);
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            StatusText.Text = "Güncelleme başarısız: " + ex.Message;
            MessageBox.Show("Güncelleme yapılamadı:\n" + ex.Message +
                            "\n\nKurulum dosyasını GitHub'dan elle indirebilirsin.", "Padless");
            Progress.Visibility = Visibility.Collapsed;
            InstallButton.IsEnabled = CheckButton.IsEnabled = true;
        }
    }

    private void Repo_Click(object sender, RoutedEventArgs e) => Updater.OpenUrl(Updater.RepoUrl);
    private void Releases_Click(object sender, RoutedEventArgs e) => Updater.OpenUrl(Updater.ReleasesUrl);
}
