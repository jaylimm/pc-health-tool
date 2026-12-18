using System.Windows.Controls;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

/// <summary>One-line key explaining the Safe / Caution / Avoid / Locked badges.</summary>
public partial class SafetyLegend : UserControl
{
    public sealed record Entry(SafetyInfo Safety, string Meaning);

    public SafetyLegend()
    {
        InitializeComponent();
        Items.ItemsSource = new[]
        {
            new Entry(new(SafetyLevel.Safe, L.T("Fine to change.")), L.T("fine")),
            new Entry(new(SafetyLevel.Caution, L.T("May affect a feature.")), L.T("may break a feature")),
            new Entry(new(SafetyLevel.Avoid, L.T("Security or Windows component.")), L.T("leave it")),
            new Entry(new(SafetyLevel.Locked, L.T("Can't be changed here.")), L.T("can't change")),
        };
    }
}
