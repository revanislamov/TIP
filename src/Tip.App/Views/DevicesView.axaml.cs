using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Tip.App.ViewModels;

namespace Tip.App.Views;

public partial class DevicesView : UserControl
{
    public DevicesView()
    {
        InitializeComponent();
        Table.SelectionChanged += (_, _) =>
        {
            if (Model is { } m) m.SelectedRows = [.. Table.SelectedItems.OfType<DeviceRow>()];
            ChooseColumns(Table.Bounds.Width);
        };
        Table.SizeChanged += (_, e) => ChooseColumns(e.NewSize.Width);
        Table.DoubleTapped += (_, e) => { if (RowAt(e.Source) is not null) Model?.EditCommand.Execute(null); };
        // A right click works on the row under the pointer, also when it was not selected before.
        Table.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(Table).Properties.IsRightButtonPressed) return;
            if (RowAt(e.Source) is { } row && !Table.SelectedItems.Contains(row)) Table.SelectedItem = row;
        }, RoutingStrategies.Tunnel);
        Table.AddHandler(KeyDownEvent, OnTableKey, RoutingStrategies.Tunnel);
    }

    /// <summary>Leaves out the less important columns instead of squeezing all of them. The panel shows their values.</summary>
    private void ChooseColumns(double width)
    {
        if (width <= 0) return;
        var c = Table.Columns;
        c[6].IsVisible = Table.SelectedItem is null;                  // cable location
        c[5].IsVisible = Table.SelectedItem is null && width >= 880;  // vendor
        c[4].IsVisible = width >= 660;                                // last 30 pings
        c[3].IsVisible = width >= 500;                                // ping
    }

    private DevicesViewModel? Model => DataContext as DevicesViewModel;

    private static DeviceRow? RowAt(object? source) =>
        (source as Control)?.FindAncestorOfType<DataGridRow>(true)?.DataContext as DeviceRow;

    private void OnTableKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete) Model?.DeleteCommand.Execute(null);
        else if (e is { Key: Key.C, KeyModifiers: KeyModifiers.Control }) Model?.CopyCommand.Execute(null);
        else if (e is { Key: Key.A, KeyModifiers: KeyModifiers.Control }) Table.SelectAll();
        else return;
        e.Handled = true;
    }

    public void FocusSearch() { SearchBox.Focus(); SearchBox.SelectAll(); }
}
