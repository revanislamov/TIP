using Avalonia.Controls;
using Avalonia.Interactivity;
using Tip.App.ViewModels;

namespace Tip.App.Views;

public partial class MapView : UserControl
{
    public MapView()
    {
        InitializeComponent();
        Smaller.Click += (_, _) => Canvas.Zoom(1 / 1.25);
        Larger.Click += (_, _) => Canvas.Zoom(1.25);
        Fit.Click += (_, _) => Canvas.Fit();
        Picture.Click += (_, _) => _ = (DataContext as MapViewModel)?.Main.SaveAsync($"TIP-map-{DateTime.Now:yyyy-MM-dd}", "png", Canvas.Save);
    }

    private void OnFault(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not MapFault fault || DataContext is not MapViewModel map) return;
        map.SelectMany([fault.Id]);
        Canvas.Show(fault.Id);
    }
}
