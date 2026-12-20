using Avalonia.Controls;
using Tip.App.ViewModels;

namespace Tip.App.Views;

public partial class CableView : UserControl
{
    public CableView()
    {
        InitializeComponent();
        Grids.Attach(Wall, _ => { }, () => (DataContext as CableViewModel)?.CopyIpCommand.Execute(null));
        // Nothing else happens on a click here, so it copies the address.
        Wall.DoubleTapped += (_, e) => { if (Grids.RowAt(e.Source) is DeviceRow r && DataContext is CableViewModel m) { m.Selected = r; m.EditCommand.Execute(null); } };
        Splitter.DragCompleted += (_, _) => { if (DataContext is CableViewModel m) m.RecentWidth = Split.ColumnDefinitions[2].ActualWidth; };
        DataContextChanged += (_, _) =>
        {
            if (DataContext is not CableViewModel m) return;
            void Apply()
            {
                var c = Split.ColumnDefinitions[2];
                (c.MinWidth, c.MaxWidth) = m.ShowsRecent ? (CableViewModel.MinRecent, CableViewModel.MaxRecentWidth) : (0, double.PositiveInfinity);
                c.Width = new GridLength(m.ShowsRecent ? m.RecentWidth : 0);
            }
            m.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(CableViewModel.ShowsRecent) or null or "") Apply(); };
            Apply();
        };
        Wall.Tapped += (_, e) => { if (Grids.RowAt(e.Source) is DeviceRow r) (DataContext as CableViewModel)?.Main.CopyCommand.Execute(r.Ip); };
    }
}
