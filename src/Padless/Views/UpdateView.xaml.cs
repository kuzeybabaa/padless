using System.Windows;
using System.Windows.Controls;
using Padless.Services;
using Padless.UI;

namespace Padless.Views;

public partial class UpdateView : UserControl
{
    private static AppState S => AppState.I;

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
            StateDot.State = DotState.Busy;
            StatusText.Text = $"Yeni sürüm hazır: {l.Tag} · {l.AssetSize / 1024.0 / 1024.0:0.0} MB";
            InstallButton.Visibility = Visibility.Visible;
        }
        else
        {
            StateDot.State = DotState.Ok;
            StatusText.Text = $"Güncelsin · son sürüm {l.Tag}";
            InstallButton.Visibility = Visibility.Collapsed;
        }
        NotesTitle.Text = string.IsNullOrWhiteSpace(l.Name) ? l.Tag : l.Name;
        NotesText.Text = string.IsNullOrWhiteSpace(l.Notes) ? "Not yok." : l.Notes.Replace("\r", "").Replace("**", "");
        NotesPanel.Visibility = Visibility.Visible;
    }

    private async void Check_Click(object sender, RoutedEventArgs e)
    {
        CheckButton.IsEnabled = false;
        StateDot.State = DotState.Busy;
        StatusText.Text = "Denetleniyor…";
        try
        {
            S.Latest = await Updater.GetLatestAsync();
            if (S.Latest is null)
            {
                StateDot.State = DotState.Idle;
                StatusText.Text = "GitHub'da henüz yayınlanmış bir sürüm yok.";
            }
            Show();
        }
        catch (Exception ex)
        {
            StateDot.State = DotState.Error;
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
        StateDot.State = DotState.Busy;
        StatusText.Text = "İndiriliyor…";
        try
        {
            var path = await Updater.DownloadAsync(l, new Progress<double>(p =>
            {
                Progress.Value = p;
                StatusText.Text = $"İndiriliyor… %{p * 100:0}";
            }), CancellationToken.None);
            StatusText.Text = "Kuruluyor — Padless birazdan yeniden açılacak.";
            Updater.LaunchInstaller(path);
            await Task.Delay(500);
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            StateDot.State = DotState.Error;
            StatusText.Text = "Güncelleme başarısız: " + ex.Message;
            Toasts.Show("Güncelleme yapılamadı", "Kurulum dosyasını GitHub'dan elle de indirebilirsin.", ToastKind.Error, 7000);
            Progress.Visibility = Visibility.Collapsed;
            InstallButton.IsEnabled = CheckButton.IsEnabled = true;
        }
    }

    private void Repo_Click(object sender, RoutedEventArgs e) => Updater.OpenUrl(Updater.RepoUrl);
    private void Releases_Click(object sender, RoutedEventArgs e) => Updater.OpenUrl(Updater.ReleasesUrl);
}
