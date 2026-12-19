using System.ComponentModel;
using Avalonia.Controls;
using Tip.App.ViewModels;

namespace Tip.App.Views;

public partial class NmapView : UserControl
{
    private NmapViewModel? _model;

    public NmapView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (_model is not null) _model.PropertyChanged -= OnModel;
            _model = DataContext as NmapViewModel;
            if (_model is not null) _model.PropertyChanged += OnModel;
            ShowHints();
        };
    }

    private void OnModel(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName is nameof(NmapViewModel.HasPorts) or nameof(NmapViewModel.NeedsAdmin)) ShowHints(); }

    /// <summary>The explanation of the chosen item stays visible under its list.</summary>
    private void ShowHints()
    {
        if (_model is not { } m) return;
        static string Hint(IReadOnlyList<NmapItem> items, int i) => i >= 0 && i < items.Count ? items[i].Hint : "";
        (ScanHint.Text, PortsHint.Text) = (Hint(m.Scans, m.ScanIndex), Hint(m.Ports, m.PortsIndex));
        (DiscoveryHint.Text, SpeedHint.Text) = (Hint(m.Discovery, m.DiscoveryIndex), Hint(m.Speeds, m.SpeedIndex));
    }
}
