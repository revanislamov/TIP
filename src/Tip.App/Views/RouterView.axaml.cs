using Avalonia.Controls;
using Tip.App.ViewModels;

namespace Tip.App.Views;

public partial class RouterView : UserControl
{
    private RouterViewModel? _model;

    public RouterView()
    {
        InitializeComponent();
        Grids.Attach(Table, rows => { if (_model is { } m) m.SelectedRows = rows; }, () => _model?.CopyIpCommand.Execute(null));
        DataContextChanged += (_, _) =>
        {
            if (_model is not null) _model.PropertyChanged -= OnModel;
            _model = DataContext as RouterViewModel;
            if (_model is not null) _model.PropertyChanged += OnModel;
            ShowSection();
        };
    }

    private void OnModel(object? sender, System.ComponentModel.PropertyChangedEventArgs e) { if (e.PropertyName == nameof(RouterViewModel.Section)) ShowSection(); }
    private void ShowSection() => (VlanTable.IsVisible, PortTable.IsVisible) = (_model?.Section == 1, _model?.Section == 2);
}
