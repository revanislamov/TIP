using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Tip.App.ViewModels;

namespace Tip.App.Views;

public partial class DevicesView : UserControl
{
    // Columns in the order of DevicesView.axaml.
    private const int Ping = 4, Mac = 5, Last = 6, Product = 7, Location = 8;

    public DevicesView()
    {
        InitializeComponent();
        void Selected(IReadOnlyList<CheckRow> rows) { if (Model is { } m) m.SelectedRows = rows; }
        void Copy() => Model?.CopyCommand.Execute(null);
        Grids.Attach(Table, Selected, Copy);
        Grids.Attach(Wall, Selected, Copy);
        Table.SelectionChanged += (_, _) => ChooseColumns(Table.Bounds.Width);
        Table.SizeChanged += (_, e) => ChooseColumns(e.NewSize.Width);
        foreach (var list in new Control[] { Table, Wall })
        {
            list.DoubleTapped += (_, e) => { if (e.Source is not CheckBox && Grids.RowAt(e.Source) is not null) Model?.EditCommand.Execute(null); };
            list.AddHandler(KeyDownEvent, (_, e) => { if (e.Key == Key.Delete) { Model?.DeleteCommand.Execute(null); e.Handled = true; } }, RoutingStrategies.Tunnel);
        }
    }

    /// <summary>Leaves out the less important columns instead of squeezing all of them. The panel shows their values.</summary>
    private void ChooseColumns(double width)
    {
        if (width <= 0) return;
        var c = Table.Columns;
        var panel = Table.SelectedItem is not null;
        c[Location].IsVisible = !panel && width >= 800;
        c[Product].IsVisible = !panel;
        c[Last].IsVisible = width >= 1160;
        c[Mac].IsVisible = width >= 680;
        c[Ping].IsVisible = width >= 500;
    }

    private DevicesViewModel? Model => DataContext as DevicesViewModel;

    public void FocusSearch() { SearchBox.Focus(); SearchBox.SelectAll(); }
}
