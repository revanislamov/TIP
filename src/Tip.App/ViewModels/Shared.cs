using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tip.App.Services;
using Tip.Core.Data;
using Tip.Core.Mac;

namespace Tip.App.ViewModels;

/// <summary>A row with a check box.</summary>
public abstract partial class CheckRow : ObservableObject
{
    [ObservableProperty] public partial bool IsChecked { get; set; }
    internal Action? CheckChanged { get; set; }
    partial void OnIsCheckedChanged(bool value) => CheckChanged?.Invoke();
}

/// <summary>The check boxes of one list. Only rows that the user can see are counted, so a hidden row is never changed.</summary>
public sealed partial class CheckGroup(Func<IEnumerable<CheckRow>> visible) : ObservableObject
{
    private bool _busy;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Any), nameof(Text))] public partial int Count { get; set; }
    public bool Any => Count > 0;
    public string Text => L.F("Check.Count", Count);

    /// <summary>Null when only some rows are checked.</summary>
    public bool? All
    {
        get { var n = visible().Count(); return Count == 0 ? false : Count >= n ? true : null; }
        set
        {
            _busy = true;
            foreach (var r in visible()) r.IsChecked = value == true;
            _busy = false;
            Update();
        }
    }

    public IEnumerable<CheckRow> Checked => visible().Where(r => r.IsChecked);
    public void Watch(CheckRow row) => row.CheckChanged = Update;

    public void Update()
    {
        if (_busy) return;
        Count = visible().Count(r => r.IsChecked);
        OnPropertyChanged(nameof(All));
        OnPropertyChanged(nameof(Text));
    }

    [RelayCommand] private void Clear() => All = false;
}

/// <summary>List or tiles. The order is the same as in LayoutPicker.axaml.</summary>
public sealed partial class LayoutChoice : ObservableObject
{
    private static readonly int[] Sizes = [0, 0, 2, 3, 4, 5, 6, 8, 10];
    private readonly TipDatabase _db;
    private readonly string _key;

    public LayoutChoice(TipDatabase db, string key, int standard)
    {
        (_db, _key) = (db, "view." + key);
        Index = int.TryParse(db.GetSetting(_key), out var i) && i >= 0 && i < Sizes.Length ? i : standard;
    }

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsList), nameof(IsTiles), nameof(Columns))] public partial int Index { get; set; }
    public bool IsList => Index == 0;
    public bool IsTiles => Index > 0;
    /// <summary>0 means that the number is chosen so that all tiles fit on the screen.</summary>
    public int Columns => Index >= 0 ? Sizes[Index] : 0;

    partial void OnIndexChanged(int value) { if (_key is not null && value >= 0) _db.SetSetting(_key, value.ToString()); }
}

/// <summary>Data of devices as text.</summary>
public static class Describe
{
    public static string Vendor(Vendor v) => v.Kind switch { VendorKind.Known => v.Name, VendorKind.Random => L.T("Vendor.Random"), _ => "" };
    public static string Kind(DeviceKind k) => k == DeviceKind.Unknown ? "" : L.T($"Kind.{k}");
    public static string Product(DeviceKind k, string model) =>
        model.Length == 0 ? Kind(k) : k == DeviceKind.Unknown ? model : $"{Kind(k)}: {model}";

    /// <summary>Rows for the clipboard, so that they paste into Excel as a table.</summary>
    public static string Table(IEnumerable<IEnumerable<string>> rows) =>
        string.Join(Environment.NewLine, rows.Select(r => string.Join('\t', r.Select(c => c.Replace('\t', ' ').ReplaceLineEndings(" ")))));
}
