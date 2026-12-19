using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Tip.App.ViewModels;

namespace Tip.App.Views;

public partial class MainWindow : Window, IUi
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        DialogLayer.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && DialogLayer.IsVisible)
                Dispatcher.UIThread.Post(() => (DialogLayer.GetVisualDescendants().OfType<TextBox>().FirstOrDefault() as Control ?? AcceptButton).Focus(), DispatcherPriority.Background);
        };
    }

    private MainViewModel? Model => DataContext as MainViewModel;

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (Model is not { } m) return;
        var ctrl = e.KeyModifiers == KeyModifiers.Control;
        if (m.Dialog is { } dialog)
        {
            var inField = (e.Source as Control)?.FindAncestorOfType<TextBox>(true) is { AcceptsReturn: false };
            if (e.Key == Key.Escape) dialog.Cancel();
            else if (e.Key == Key.Enter && inField) dialog.OkCommand.Execute(null);
            else if (e.Key != Key.F5 && !(ctrl && e.Key is Key.N or Key.F && ctrl)) return;
        }
        else if (ctrl && e.Key == Key.N) m.AddDeviceCommand.Execute(null);
        else if (ctrl && e.Key == Key.F)
        {
            m.PageIndex = 0;
            Dispatcher.UIThread.Post(() => this.GetVisualDescendants().OfType<DevicesView>().FirstOrDefault()?.FocusSearch(), DispatcherPriority.Background);
        }
        else if (e.Key == Key.F5) m.Devices.PingNowCommand.Execute(null);
        else return;
        e.Handled = true;
    }

    public async Task<Stream?> SaveFileAsync(string name, string extension)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = name,
            DefaultExtension = extension,
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType(extension.ToUpperInvariant()) { Patterns = ["*." + extension] }],
        });
        return file is null ? null : await file.OpenWriteAsync();
    }

    public async Task<Stream?> OpenFileAsync(string extension)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            FileTypeFilter = [new FilePickerFileType(extension.ToUpperInvariant()) { Patterns = ["*." + extension] }],
        });
        return files.Count == 0 ? null : await files[0].OpenReadAsync();
    }

    public async Task CopyAsync(string text) { if (Clipboard is { } c) await c.SetTextAsync(text); }

    public void OpenUri(string uri) => _ = Launcher.LaunchUriAsync(new Uri(uri));
}
