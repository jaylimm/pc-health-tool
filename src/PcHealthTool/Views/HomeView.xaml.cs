using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using PcHealthTool.Models;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

/// <summary>The first page: checks the whole PC with one button, or finds the right place from everyday words.</summary>
public partial class HomeView : UserControl
{
    private enum CheckState { Idle, Running, Done }

    public enum PartState { Checking, Done, Failed }

    /// <summary>One page's scan, run as part of "Check my PC".</summary>
    public sealed class CheckPart(AppPage page, Func<Task<IReadOnlyList<Finding>?>> scan) : ObservableObject
    {
        private PartState _state;
        public AppPage Page { get; } = page;
        public PartState State
        {
            get => _state;
            set { if (Set(ref _state, value)) OnPropertyChanged(nameof(Text)); }
        }

        public string Text => L.F("{0}: {1}", Page.Title(), State switch
        {
            PartState.Checking => L.T("Checking…"),
            PartState.Failed => L.T("Failed"),
            _ => L.T("Done"),
        });

        public async Task RunAsync()
        {
            State = PartState.Checking;
            State = await scan() is null ? PartState.Failed : PartState.Done;
        }
    }

    public enum ResultKind { InThisApp, OpensWindows, Shortcut, RiskyTool }

    /// <summary>A search result as shown on the page.</summary>
    public sealed record Result(Problem Problem)
    {
        public ResultKind Kind => Problem.Target switch
        {
            ProblemTarget.Page => ResultKind.InThisApp,
            ProblemTarget.Windows { Warning: not null } => ResultKind.RiskyTool,
            ProblemTarget.Windows => ResultKind.OpensWindows,
            _ => ResultKind.Shortcut,
        };

        public string Title => L.T(Problem.Title);
        public string Detail => L.T(Problem.Detail);

        public string TagText => Kind switch
        {
            ResultKind.InThisApp => L.T("In this app"),
            ResultKind.OpensWindows => L.T("Opens Windows"),
            ResultKind.RiskyTool => L.T("Risky tool"),
            _ => L.T(Problem.Shortcut!),
        };

        public string ShortcutText => Problem.Shortcut is { } keys && Kind != ResultKind.Shortcut ? L.F("Without this app: {0}", L.T(keys)) : "";

        public string ButtonText => Problem.Target is ProblemTarget.Page p ? L.F("Go to {0}", p.AppPage.Title()) : L.T("Open");
        public string ButtonHelp => Problem.Target is ProblemTarget.Windows w ? L.F("Opens {0} in Windows", L.T(w.Name)) : ButtonText;
    }

    /// <summary>A topic tile.</summary>
    public sealed record TopicTile(TopicInfo Info)
    {
        public string Title => L.T(Info.Title);
        public string Detail => L.T(Info.Detail);
    }

    /// <summary>The topic being browsed. Searching or checking the PC leaves it.</summary>
    private TopicTile? _topic;
    private Button? _openedTile;
    private CheckState _check = CheckState.Idle;
    private IReadOnlyList<CheckPart> _parts = [];
    private DateTime _checkedAt;

    public HomeView()
    {
        InitializeComponent();
        AutomationProperties.SetName(SearchBox, L.T("Describe your problem"));
        AutomationProperties.SetName(ClearButton, L.T("Clear search"));
        TopicsList.ItemsSource = ProblemCatalog.Topics.Select(t => new TopicTile(t)).ToList();
        FindingsStore.Changed += Findings_Changed;
    }

    /// <summary>Sets the scans that "Check my PC" runs.</summary>
    public void SetParts(IReadOnlyList<CheckPart> parts) => PartsList.ItemsSource = _parts = parts;

    // ---------- Check my PC ----------

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        ShowTopic(null);
        Scroller.ScrollToTop();
        if (_check == CheckState.Running) return;

        _check = CheckState.Running;
        ShowCheck();
        await Task.WhenAll(_parts.Select(p => p.RunAsync()));
        _checkedAt = DateTime.Now;
        _check = CheckState.Done;
        ShowCheck();
    }

    /// <summary>A page was scanned again from its own button: show its new results here too.</summary>
    private void Findings_Changed(AppPage page)
    {
        if (_check != CheckState.Done || _parts.FirstOrDefault(p => p.Page == page) is not { } part) return;
        part.State = PartState.Done;
        ShowCheck();
    }

    private void ShowCheck()
    {
        bool running = _check == CheckState.Running;
        ProgressPanel.Visibility = VisibleIf(running);
        ScanButton.Visibility = CheckIcon.Visibility = VisibleIf(!running);
        if (running)
        {
            CheckTitle.Text = L.T("Checking your PC. Nothing is being changed.");
            CheckText.Text = L.T("This can take a minute. You can use other pages while it runs.");
            Findings.Findings = null;
        }
        else
        {
            ScanButton.Content = L.T("Check again");
            var results = Results();
            foreach (var action in results.Select(f => f.Action).OfType<FindingAction>())
            {
                action.PropertyChanged -= Fix_Changed;
                action.PropertyChanged += Fix_Changed;
            }
            Findings.Findings = results.Where(f => f.Severity >= Severity.Warning).OrderByDescending(f => f.Severity).ToList();
            ShowSummary();
        }
        ShowArea();
    }

    private List<Finding> Results() =>
        _parts.Where(p => p.State == PartState.Done).SelectMany(p => FindingsStore.For(p.Page)).ToList();

    private void Fix_Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FindingAction.State) && _check == CheckState.Done) ShowSummary();
    }

    private void ShowSummary()
    {
        var results = Results();
        int open = results.Count(f => f.Severity >= Severity.Warning && f.Action?.State != FixState.Applied);
        var failed = _parts.Where(p => p.State == PartState.Failed).Select(p => p.Page.Title()).ToList();
        bool good = open == 0 && failed.Count == 0;

        CheckTitle.Text = good ? L.T("Everything looks good")
            : open == 1 ? L.T("1 thing to look at")
            : open > 1 ? L.F("{0} things to look at", open)
            : L.T("The check did not finish");
        int fine = results.Count - open;
        CheckText.Text = (fine == 0 ? "" : (fine == 1 ? L.T("1 other result needs no action.") : L.F("{0} other results need no action.", fine)) + " ") +
            L.F("Checked at {0:HH:mm}.", _checkedAt) +
            (failed.Count > 0 ? Environment.NewLine + L.F("Could not check: {0}. Open the page to see why.", string.Join(", ", failed)) : "");
        CheckGlyph.Text = good ? "\uE73E" : "\uE7BA";
        CheckGlyph.SetResourceReference(TextBlock.ForegroundProperty, good ? "AccentText" : "WarnText");
        CheckIcon.SetResourceReference(Border.BackgroundProperty, good ? "AccentSoft" : "WarnBackground");
    }

    /// <summary>Puts the button under the text when the card is narrow (small window, big text).</summary>
    private void CheckCard_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        bool narrow = e.NewSize.Width < 520;
        DockPanel.SetDock(ScanButton, narrow ? Dock.Bottom : Dock.Right);
        ScanButton.Margin = narrow ? new Thickness(0, 16, 0, 0) : new Thickness(20, 0, 0, 0);
    }

    // ---------- Search and topics ----------

    private bool IsSearching => !string.IsNullOrWhiteSpace(SearchBox.Text);

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsSearching) _topic = null;
        ShowArea();
        if (IsSearching) Dispatcher.BeginInvoke(MakeRoomForResults, DispatcherPriority.Loaded);
    }

    /// <summary>Clears the search and lists one topic, or all topics when null.</summary>
    private void ShowTopic(TopicTile? topic)
    {
        SearchBox.Clear();
        _topic = topic;
        ShowArea();
    }

    /// <summary>In a small window or with big text the results would start below the visible part of the page.</summary>
    private void MakeRoomForResults()
    {
        const double roomForOneResult = 150;
        double top = SearchBox.TranslatePoint(new Point(0, 0), (UIElement)Scroller.Content).Y;
        double below = Scroller.VerticalOffset + Scroller.ViewportHeight - (top + SearchBox.ActualHeight);
        if (below < roomForOneResult) Scroller.ScrollToVerticalOffset(top);
    }

    /// <summary>Below the search box: search results while there is text, else the open topic, else what the check found and all topics.</summary>
    private void ShowArea()
    {
        var query = SearchBox.Text.Trim();
        IReadOnlyList<Problem> problems = IsSearching ? ProblemSearch.Find(query) : _topic is { } topic ? ProblemCatalog.In(topic.Info.Topic) : [];
        bool browsing = !IsSearching && _topic is null;

        ResultsList.ItemsPanel = (ItemsPanelTemplate)FindResource(_topic?.Info.Topic == Topic.Shortcuts ? "TwoColumns" : "OneColumn");
        ResultsList.ItemsSource = problems.Select(p => new Result(p)).ToList();
        ResultsTitle.Text = _topic?.Title ?? L.T("Best matches");
        NoMatchTitle.Text = L.F("No match for \"{0}\"", query);
        ClearButton.Visibility = VisibleIf(SearchBox.Text.Length > 0);
        BackButton.Visibility = VisibleIf(_topic is not null);
        ResultsPanel.Visibility = VisibleIf(problems.Count > 0);
        NoMatchPanel.Visibility = VisibleIf(IsSearching && problems.Count == 0);
        FoundPanel.Visibility = VisibleIf(browsing && Findings.Findings is List<Finding> { Count: > 0 });
        TopicsPanel.Visibility = VisibleIf(browsing);
    }

    private static Visibility VisibleIf(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) ShowTopic(null);
        else if (e.Key == Key.Enter && IsSearching && ResultsList.Items.OfType<Result>().FirstOrDefault() is { } best) Open(best);
        else return;
        e.Handled = true;
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Clear();
        SearchBox.Focus();
    }

    private void Topic_Click(object sender, RoutedEventArgs e)
    {
        _openedTile = (Button)sender;
        ShowTopic((TopicTile)_openedTile.DataContext);
        Dispatcher.BeginInvoke(() => { MakeRoomForResults(); BackButton.Focus(); }, DispatcherPriority.Loaded);
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        ShowTopic(null);
        Dispatcher.BeginInvoke(() => _openedTile?.Focus(), DispatcherPriority.Loaded);
    }

    private void TwoColumns_SizeChanged(object sender, SizeChangedEventArgs e) =>
        ((UniformGrid)sender).Columns = e.NewSize.Width < 640 ? 1 : 2;

    /// <summary>As many tiles per row as fit, at least two.</summary>
    private void TopicsGrid_SizeChanged(object sender, SizeChangedEventArgs e) =>
        ((UniformGrid)sender).Columns = Math.Max(2, (int)(e.NewSize.Width / 215));

    private void Result_Click(object sender, RoutedEventArgs e) => Open((Result)((Button)sender).DataContext);

    private void Open(Result result)
    {
        switch (result.Problem.Target)
        {
            case ProblemTarget.Page p:
                (Window.GetWindow(this) as MainWindow)?.GoToPage(p.AppPage);
                break;
            case ProblemTarget.Windows w when w.Warning is null || Ui.ConfirmRiskyTool(L.T(w.Name), L.T(w.Warning)):
                Ui.Open(w.Command);
                break;
        }
    }
}
