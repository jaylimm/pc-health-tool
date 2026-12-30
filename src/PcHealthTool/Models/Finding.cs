using PcHealthTool.Services;

namespace PcHealthTool.Models;

public enum Severity { Ok, Info, Warning, Critical }

public enum RiskLevel { None, Low, Medium, High }

public enum FixState { Ready, Running, Applied }

/// <summary>An optional one-click fix attached to a finding. Always confirmed by the user first.</summary>
public sealed class FindingAction : ObservableObject
{
    private FixState _state;

    public required string Label { get; init; }
    public required Func<Task<string>> Execute { get; init; }
    public RiskLevel Risk { get; init; } = RiskLevel.Low;
    public bool NeedsAdmin { get; init; }
    public string ConfirmText { get; init; } = "";

    /// <summary>Kept here, not on a button, because Home and the finding's own page show the same fix.</summary>
    public FixState State
    {
        get => _state;
        set
        {
            if (!Set(ref _state, value)) return;
            OnPropertyChanged(nameof(ButtonText));
            OnPropertyChanged(nameof(CanRun));
        }
    }

    public string ButtonText => State == FixState.Applied ? L.T("✓ Done") : Label;
    public bool CanRun => State == FixState.Ready;
}

public sealed class Finding
{
    public required string Category { get; init; }
    public required string Title { get; init; }
    public Severity Severity { get; init; } = Severity.Info;
    public string Detail { get; init; } = "";
    public IReadOnlyList<string> FixSteps { get; init; } = [];
    public RiskLevel FixRisk { get; init; } = RiskLevel.None;
    public bool FixNeedsAdmin { get; init; }
    public FindingAction? Action { get; init; }
    /// <summary>The page whose scan found this. Set when the results are stored.</summary>
    public AppPage? Page { get; set; }

    public string SeverityIcon => Severity switch
    {
        Severity.Critical => L.T("●  CRITICAL"),
        Severity.Warning => L.T("●  WARNING"),
        Severity.Info => L.T("●  INFO"),
        _ => L.T("●  OK"),
    };

    public string SeverityColor => SeverityToColor(Severity);

    public string SeveritySoftColor => Severity switch
    {
        Severity.Critical => "#F9DEDC",
        Severity.Warning => "#FBEFD5",
        Severity.Info => "#E3ECF5",
        _ => "#DCEBE1",
    };

    public string SeverityGlyph => Severity switch
    {
        Severity.Critical => "\uEA39",
        Severity.Warning => "\uE7BA",
        Severity.Info => "\uE946",
        _ => "\uE73E",
    };

    public string SeverityLabel => SeverityText(Severity);

    public static string SeverityText(Severity s) => s switch
    {
        Severity.Critical => L.T("Critical"),
        Severity.Warning => L.T("Warning"),
        Severity.Info => L.T("Info"),
        _ => L.T("OK"),
    };

    public static string RiskText(RiskLevel r) => r switch
    {
        RiskLevel.Low => L.T("Low"),
        RiskLevel.Medium => L.T("Medium"),
        RiskLevel.High => L.T("High"),
        _ => L.T("None"),
    };

    public string OpenPageText => Page is { } page ? L.F("Open {0}", page.Title()) : "";

    public bool HasFixSteps => FixSteps.Count > 0;
    public bool HasAction => Action is not null;
    public bool HasDetail => !string.IsNullOrWhiteSpace(Detail);

    public string FixStepsText => string.Join(Environment.NewLine, FixSteps.Select((s, i) => $"{i + 1}. {s}"));

    public string FixRiskText =>
        L.F("Risk of fix: {0}", RiskText(FixRisk)) + (FixNeedsAdmin ? L.T("  ·  Needs administrator") : "");

    public static string SeverityToColor(Severity s) => s switch
    {
        Severity.Critical => "#A1302A",
        Severity.Warning => "#8A5A00",
        Severity.Info => "#2D5F8B",
        _ => "#2F6B4F",
    };
}
