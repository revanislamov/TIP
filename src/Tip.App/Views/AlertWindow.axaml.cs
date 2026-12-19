using Avalonia.Controls;
using Tip.App.ViewModels;

namespace Tip.App.Views;

/// <summary>Shows the alert cards in the centre of the screen, also when the main window is hidden.</summary>
public partial class AlertWindow : Window
{
    public AlertWindow() => InitializeComponent();

    public AlertWindow(CableViewModel cable, bool motion) : this()
    {
        DataContext = cable;
        Classes.Set("motion", motion);
        Closing += (_, e) =>
        {
            if (e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown) return;
            e.Cancel = true;
            cable.Open.Clear();
        };
        cable.Open.CollectionChanged += (_, _) =>
        {
            if (cable.Open.Count == 0) Hide();
            else if (!IsVisible) Show();
        };
    }
}
