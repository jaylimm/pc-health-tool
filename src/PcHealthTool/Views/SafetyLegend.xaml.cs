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
            new Entry(new(SafetyLevel.Safe, "Fine to change."), "fine"),
            new Entry(new(SafetyLevel.Caution, "May affect a feature."), "may break a feature"),
            new Entry(new(SafetyLevel.Avoid, "Security or Windows component."), "leave it"),
            new Entry(new(SafetyLevel.Locked, "Can't be changed here."), "can't change"),
        };
    }
}
