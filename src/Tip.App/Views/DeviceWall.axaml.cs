using Avalonia;
using Avalonia.Controls;

namespace Tip.App.Views;

/// <summary>Devices as tiles. The number of columns is in Tag; 0 fits all of them on the screen.</summary>
public partial class DeviceWall : ListBox
{
    public static readonly StyledProperty<bool> CanCheckProperty = AvaloniaProperty.Register<DeviceWall, bool>(nameof(CanCheck));
    public DeviceWall() => InitializeComponent();
    protected override Type StyleKeyOverride => typeof(ListBox);
    public bool CanCheck { get => GetValue(CanCheckProperty); set => SetValue(CanCheckProperty, value); }
}
