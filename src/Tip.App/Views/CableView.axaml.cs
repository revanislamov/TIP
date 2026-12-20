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
        Wall.Tapped += (_, e) => { if (Grids.RowAt(e.Source) is DeviceRow r) (DataContext as CableViewModel)?.Main.CopyCommand.Execute(r.Ip); };
    }
}
