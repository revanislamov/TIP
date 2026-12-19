using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Tip.App.ViewModels;

namespace Tip.App.Views;

/// <summary>Selection, right click and Ctrl+C, the same in every list.</summary>
internal static class Grids
{
    public static CheckRow? RowAt(object? source) =>
        (source as Control)?.GetSelfAndVisualAncestors().OfType<Control>().FirstOrDefault(c => c is DataGridRow or ListBoxItem)?.DataContext as CheckRow;

    // Only the list that is shown reports its selection; the hidden one follows it.
    public static void Attach(DataGrid table, Action<IReadOnlyList<CheckRow>> selected, Action copy)
    {
        table.SelectionChanged += (_, _) => { if (table.IsVisible) selected([.. table.SelectedItems.OfType<CheckRow>()]); };
        // A right click works on the row under the pointer, also when it was not selected before.
        OnRightClick(table, row => { if (!table.SelectedItems.Contains(row)) table.SelectedItem = row; });
        OnKeys(table, () => table.SelectedItems.OfType<CheckRow>(), table.SelectAll, copy);
    }

    public static void Attach(ListBox tiles, Action<IReadOnlyList<CheckRow>> selected, Action copy)
    {
        tiles.SelectionChanged += (_, _) => { if (tiles.IsVisible) selected([.. tiles.SelectedItems!.OfType<CheckRow>()]); };
        OnRightClick(tiles, row => { if (!tiles.SelectedItems!.Contains(row)) tiles.SelectedItem = row; });
        OnKeys(tiles, () => tiles.SelectedItems!.OfType<CheckRow>(), tiles.SelectAll, copy);
    }

    private static void OnRightClick(Control list, Action<CheckRow> select) =>
        list.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (e.GetCurrentPoint(list).Properties.IsRightButtonPressed && RowAt(e.Source) is { } row) select(row);
        }, RoutingStrategies.Tunnel);

    private static void OnKeys(Control list, Func<IEnumerable<CheckRow>> rows, Action selectAll, Action copy) =>
        list.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e is { Key: Key.C, KeyModifiers: KeyModifiers.Control }) copy();
            else if (e is { Key: Key.A, KeyModifiers: KeyModifiers.Control }) selectAll();
            else if (e.Key == Key.Space && e.Source is not CheckBox) foreach (var r in rows().ToList()) r.IsChecked = !r.IsChecked;
            else return;
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
}
