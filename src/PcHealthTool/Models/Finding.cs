namespace PcHealthTool.Models;

public enum Severity { Ok, Info, Warning, Critical }

public enum RiskLevel { None, Low, Medium, High }

/// <summary>An optional one-click fix attached to a finding. Always confirmed by the user first.</summary>
public sealed class FindingAction
{
    public required string Label { get; init; }
    public required Func<Task<string>> Execute { get; init; }
    public RiskLevel Risk { get; init; } = RiskLevel.Low;
    public bool NeedsAdmin { get; init; }
    public string ConfirmText { get; init; } = "";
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

    public string SeverityIcon => Severity switch
    {
        Severity.Critical => "●  CRITICAL",
        Severity.Warning => "●  WARNING",
        Severity.Info => "●  INFO",
        _ => "●  OK",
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

    public string SeverityLabel => Severity == Severity.Ok ? "OK" : Severity.ToString();

    public bool HasFixSteps => FixSteps.Count > 0;
    public bool HasAction => Action is not null;
    public bool HasDetail => !string.IsNullOrWhiteSpace(Detail);

    public string FixStepsText => string.Join(Environment.NewLine, FixSteps.Select((s, i) => $"{i + 1}. {s}"));

    public string FixRiskText =>
        $"Risk of fix: {FixRisk}" + (FixNeedsAdmin ? "  ·  Needs administrator" : "");

    public static string SeverityToColor(Severity s) => s switch
    {
        Severity.Critical => "#A1302A",
        Severity.Warning => "#8A5A00",
        Severity.Info => "#2D5F8B",
        _ => "#2F6B4F",
    };
}
