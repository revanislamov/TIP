using System.Reflection;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Data;
using Tip.Core.Mac;
using Tip.Core.Monitoring;

namespace Tip.App.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private static readonly string[] Themes = ["system", "light", "dark"], Sounds = ["off", "tone", "az", "en"];
    private readonly MainViewModel _main;
    private readonly bool _ready;

    public SettingsViewModel(MainViewModel main)
    {
        _main = main;
        Load();
        _ready = true;
    }

    private TipDatabase Db => _main.Session.Db;

    private void Load()
    {
        ThemeIndex = Math.Max(0, Array.IndexOf(Themes, Db.GetSetting("theme")));
        LanguageIndex = Math.Max(0, Array.IndexOf(L.Languages, Db.GetSetting("language")));
        // Version 1.0 stored "on" or "off".
        SoundIndex = Db.GetSetting("sound") is { } s && Array.IndexOf(Sounds, s) is >= 0 and var i ? i : 2;
        Tray = Db.GetSetting("tray") != "off";
        ApplyTheme();
        L.Use(L.Languages[LanguageIndex]);
        Refresh();
    }

    [ObservableProperty] public partial int ThemeIndex { get; set; }
    [ObservableProperty] public partial int LanguageIndex { get; set; }
    /// <summary>0 off, 1 tone, 2 spoken in Azerbaijani, 3 spoken in English.</summary>
    [ObservableProperty] public partial int SoundIndex { get; set; }
    public bool HasSound => SoundIndex > 0;
    /// <summary>The language to speak, or null when only a tone is wanted.</summary>
    public string? VoiceLanguage => SoundIndex >= 2 ? Sounds[SoundIndex] : null;
    public string SoundHint
    {
        get
        {
            if (VoiceLanguage is not { } language) return "";
            var said = Announcer.Say(language, _main.Session.Platform.Speech?.Languages ?? [], 1, false);
            return said is null ? L.T("Set.NoVoice") : said.Value.Voice != language ? L.T("Set.OtherVoice") : "";
        }
    }
    [ObservableProperty] public partial bool Tray { get; set; }
    [ObservableProperty] public partial string VendorText { get; set; } = "";
    [ObservableProperty] public partial bool IsDownloading { get; set; }

    public bool SoundSupported => _main.Session.Platform.Sound.IsSupported;
    public bool AutostartSupported => _main.Session.Platform.Autostart.IsSupported;
    public bool Autostart
    {
        get => AutostartSupported && _main.Session.Platform.Autostart.IsEnabled;
        set { _main.Session.Platform.Autostart.IsEnabled = value; OnPropertyChanged(); }
    }

    public string NmapText => _main.Scan is { Nmap: { IsInstalled: true } n } ? L.F("Set.NmapFound", n.Version) : L.T("Set.NmapNone");
    public string VersionText => L.F("Set.Version", typeof(SettingsViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0]);

    partial void OnThemeIndexChanged(int value) { if (value < 0) return; ApplyTheme(); Store("theme", Themes[value]); }
    partial void OnSoundIndexChanged(int value)
    {
        if (value < 0) return;
        Store("sound", Sounds[value]);
        OnPropertyChanged(nameof(HasSound));
        OnPropertyChanged(nameof(SoundHint));
    }
    partial void OnTrayChanged(bool value) => Store("tray", value ? "on" : "off");
    partial void OnLanguageIndexChanged(int value)
    {
        if (!_ready || value < 0) return;
        Store("language", L.Languages[value]);
        L.Use(L.Languages[value]);
        _main.RefreshTexts();
    }

    private void Store(string key, string value) { if (_ready) Db.SetSetting(key, value); }

    private void ApplyTheme()
    {
        if (Application.Current is { } app)
            app.RequestedThemeVariant = ThemeIndex switch { 1 => ThemeVariant.Light, 2 => ThemeVariant.Dark, _ => ThemeVariant.Default };
    }

    [RelayCommand] private void TestSound() => _main.Cable.Announce(12, false);

    public void Refresh()
    {
        OnPropertyChanged(nameof(SoundHint));
        var n = _main.Session.Vendors.Count;
        VendorText = n > 0 ? L.F("Set.VendorsCount", n.ToString("N0")) : L.T("Set.VendorsNone");
        OnPropertyChanged(nameof(NmapText));
        OnPropertyChanged(nameof(VersionText));
        OnPropertyChanged(nameof(Autostart));
    }

    [RelayCommand]
    private async Task DownloadVendors()
    {
        if (IsDownloading) return;
        IsDownloading = true;
        var progress = new Progress<double>(p => { if (IsDownloading) VendorText = L.F("Set.VendorsUpdating", (int)(p * 100)); });
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
            await Task.Run(async () =>
            {
                await VendorFile.DownloadAsync(http, _main.Session.VendorPath, progress, CancellationToken.None);
                _main.Session.ReloadVendors();
            });
            IsDownloading = false;
            _main.Devices.Refresh();
            Refresh();
            _main.Say(L.T("Set.VendorsDone"));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _main.Session.Log(e);
            IsDownloading = false;
            VendorText = L.T("Set.VendorsFailed");
        }
    }

    [RelayCommand]
    private Task Export() => _main.SaveAsync($"TIP-backup-{DateTime.Now:yyyy-MM-dd}", "json", s => Backup.Export(Db, s));

    [RelayCommand]
    private async Task Import()
    {
        await using var file = await _main.Ui.OpenFileAsync("json");
        if (file is null) return;
        try
        {
            var n = Backup.Import(Db, file);
            _main.Session.Reload();
            Load();
            _main.Devices.Reload();
            _main.RefreshTexts();
            _main.Say(L.F("Msg.Imported", n));
        }
        catch (BackupException e) { _main.Say(L.T(e.Problem == BackupProblem.Newer ? "Msg.ImportNewer" : "Msg.ImportDamaged")); }
        catch (IOException e) { _main.Session.Log(e); _main.Say(L.T("Msg.ImportDamaged")); }
    }
}
