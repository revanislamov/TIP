using Avalonia.Controls;
using Tip.App.ViewModels;

namespace Tip.App.Views;

public partial class ScanView : UserControl
{
    public ScanView()
    {
        InitializeComponent();
        Grids.Attach(Table, rows => { if (DataContext is ScanViewModel m) m.SelectedRows = rows; }, () => (DataContext as ScanViewModel)?.CopyIpCommand.Execute(null));
        Grids.Attach(Tiles, rows => { if (DataContext is ScanViewModel m) m.SelectedRows = rows; }, () => (DataContext as ScanViewModel)?.CopyIpCommand.Execute(null));
    }
}
