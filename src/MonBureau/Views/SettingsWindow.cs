using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MonBureau.Views;

/// <summary>Paramètres de MonBureau.</summary>
public static class SettingsWindow
{
    public static void Open()
    {
        var app = App.Current;
        var s = app.Settings;
        var w = Ui.DarkWindow(null, "Paramètres de MonBureau", 580);
        var chip = (Style)Application.Current.Resources["Chip"];

        // --- Steam ---
        var key = Ui.TextBox(s.SteamApiKey ?? "");
        var steamId = Ui.TextBox(s.SteamId64 ?? "");
        var getKey = Ui.Button("Obtenir ma clé Steam");
        getKey.Margin = new Thickness(0, 8, 0, 0);
        getKey.HorizontalAlignment = HorizontalAlignment.Left;
        getKey.Click += (_, _) => Process.Start(new ProcessStartInfo("https://steamcommunity.com/dev/apikey") { UseShellExecute = true });

        // --- Fond ---
        string? wallpaper = s.WallpaperPath;
        var wpWindows = new RadioButton { Style = chip, GroupName = "wp", Content = "Fond d'écran Windows", IsChecked = wallpaper == null };
        var wpCustom = new RadioButton { Style = chip, GroupName = "wp", Content = "Image perso…", IsChecked = wallpaper != null };
        var wpLabel = new TextBlock { Text = wallpaper != null ? Path.GetFileName(wallpaper) : "", FontSize = 12, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.B("#B3FFFFFF") };
        wpWindows.Checked += (_, _) => { wallpaper = null; wpLabel.Text = ""; };
        wpCustom.Click += (_, _) =>
        {
            var dlg = new OpenFileDialog { Title = "Image de fond du bureau", Filter = "Images|*.jpg;*.jpeg;*.png;*.webp;*.bmp" };
            if (dlg.ShowDialog(w) == true) { wallpaper = dlg.FileName; wpLabel.Text = Path.GetFileName(wallpaper); }
            else if (wallpaper == null) wpWindows.IsChecked = true;
        };

        // --- Démarrage ---
        var startOn = new RadioButton { Style = chip, GroupName = "start", Content = "Oui", IsChecked = s.StartWithWindows };
        var startOff = new RadioButton { Style = chip, GroupName = "start", Content = "Non", IsChecked = !s.StartWithWindows };

        // --- Masqués ---
        var unhide = Ui.Button($"Réafficher les éléments masqués ({s.Hidden.Count})");
        unhide.Margin = new Thickness(0);
        unhide.HorizontalAlignment = HorizontalAlignment.Left;
        unhide.IsEnabled = s.Hidden.Count > 0;
        unhide.Click += (_, _) => { app.Library.UnhideAll(); unhide.IsEnabled = false; ((TextBlock)unhide.Content).Text = "Réafficher les éléments masqués (0)"; };

        var save = Ui.Button("Enregistrer", primary: true);
        var cancel = Ui.Button("Fermer");
        cancel.Click += (_, _) => w.Close();
        save.Click += (_, _) =>
        {
            bool steamChanged = (s.SteamApiKey ?? "") != key.Text.Trim() || (s.SteamId64 ?? "") != steamId.Text.Trim();
            s.SteamApiKey = string.IsNullOrWhiteSpace(key.Text) ? null : key.Text.Trim();
            s.SteamId64 = string.IsNullOrWhiteSpace(steamId.Text) ? null : steamId.Text.Trim();
            s.WallpaperPath = wallpaper;
            s.StartWithWindows = startOn.IsChecked == true;
            App.SetStartWithWindows(s.StartWithWindows);
            s.Save();
            app.RefreshWallpaper();
            if (steamChanged) _ = app.Library.LoadAsync();
            w.Close();
        };

        var panel = new StackPanel();
        panel.Children.Add(Ui.Title("Paramètres"));

        panel.Children.Add(Ui.Label("Bibliothèque Steam complète (jeux non installés compris) — clé API Steam :"));
        panel.Children.Add(key);
        panel.Children.Add(getKey);
        panel.Children.Add(Ui.Label("SteamID64 (détecté automatiquement) :"));
        panel.Children.Add(steamId);

        panel.Children.Add(Ui.Label("Fond du bureau"));
        panel.Children.Add(Ui.Row(wpWindows, wpCustom, wpLabel));

        panel.Children.Add(Ui.Label("Lancer MonBureau au démarrage de Windows"));
        panel.Children.Add(Ui.Row(startOn, startOff));

        panel.Children.Add(Ui.Label("Éléments masqués"));
        panel.Children.Add(unhide);

        panel.Children.Add(Ui.Buttons(cancel, save));
        w.Content = Ui.Frame(panel);
        w.ShowDialog();
    }
}
