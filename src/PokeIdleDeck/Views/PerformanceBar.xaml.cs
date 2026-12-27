using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PokeIdleDeck.Services;

namespace PokeIdleDeck.Views;

public partial class PerformanceBar : UserControl
{
    private const int HistorySeconds = 60;
    private const long MiB = 1L << 20;
    private const long GiB = 1L << 30;
    private readonly Queue<PerformanceSnapshot> _history = new();
    private TimeSpan _now;

    public PerformanceBar() => InitializeComponent();

    public void Update(PerformanceSnapshot sample, int activeAccounts)
    {
        _now = sample.Uptime;
        _history.Enqueue(sample);
        while (_history.TryPeek(out var first) && (_now - first.Uptime).TotalSeconds > HistorySeconds)
            _history.Dequeue();

        ShowMetrics(sample);
        Accounts.Text = $"{activeAccounts} / 4";
        Processes.Text = sample.ProcessCount.ToString();
        Uptime.Text = $"{(int)_now.TotalHours:00}:{_now.Minutes:00}:{_now.Seconds:00}";

        SparklinePath.Data = Plot(Sparkline, 100, s => s.AppCpuPercent);
        if (Details.IsVisible)
            DrawCharts();
    }

    internal void RefreshLanguage()
    {
        if (_history.LastOrDefault() is { } sample) ShowMetrics(sample);
        if (Details.IsVisible) DrawCharts();
    }

    private void ShowMetrics(PerformanceSnapshot sample)
    {
        CpuSummary.Text = DeckCpu.Text = Percent(sample.AppCpuPercent);
        SystemCpu.Text = Percent(sample.SystemCpuPercent);
        RamSummary.Text = DeckRam.Text = Memory(sample.AppMemoryBytes);
        SystemRam.Text = Memory(UsedBytes(sample));
        Available.Text = Memory(sample.AvailableMemoryBytes);
        Used.Text = Percent(sample.TotalMemoryBytes is > 0 ? 100d * UsedBytes(sample) / sample.TotalMemoryBytes : null);
        Total.Text = Memory(sample.TotalMemoryBytes);
    }

    private static long? UsedBytes(PerformanceSnapshot s) => s.TotalMemoryBytes - s.AvailableMemoryBytes;
    private static string Percent(double? value) => value is null ? "—" : string.Create(Ui.Culture, $"{value:F1}%");
    private static string Memory(long? bytes) => bytes switch
    {
        null => "—",
        < GiB => string.Create(Ui.Culture, $"{bytes / (double)MiB:F0} MiB"),
        _ => string.Create(Ui.Culture, $"{bytes / (double)GiB:F2} GiB")
    };

    private void ToggleDetails(object sender, RoutedEventArgs e)
    {
        bool expand = Details.Visibility != Visibility.Visible;
        Details.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
        Chevron.Angle = expand ? 180 : 0;
        if (expand)
            DrawCharts();
    }

    private void ChartSizeChanged(object sender, SizeChangedEventArgs e) => DrawCharts();

    private void DrawCharts()
    {
        if (_history.Count == 0)
            return;

        // Shared working sets can push the deck estimate above physical capacity.
        long ceiling = _history.Max(s => Math.Max(s.AppMemoryBytes, s.TotalMemoryBytes ?? 0));
        RamScale.Text = Memory(ceiling);
        DeckCpuLine.Data = Plot(CpuChart, 100, s => s.AppCpuPercent);
        SystemCpuLine.Data = Plot(CpuChart, 100, s => s.SystemCpuPercent);
        DeckRamLine.Data = Plot(RamChart, ceiling, s => s.AppMemoryBytes);
        SystemRamLine.Data = Plot(RamChart, ceiling, s => UsedBytes(s));
    }

    private Geometry Plot(Canvas chart, double ceiling, Func<PerformanceSnapshot, double?> read)
    {
        if (ceiling <= 0 || chart.ActualWidth <= 0 || chart.ActualHeight <= 0)
            return Geometry.Empty;

        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            TimeSpan? previous = null;
            foreach (var sample in _history)
            {
                if (read(sample) is not double value)
                {
                    previous = null;
                    continue;
                }

                double age = (_now - sample.Uptime).TotalSeconds;
                var point = new Point(chart.ActualWidth * (1 - age / HistorySeconds),
                    chart.ActualHeight * (1 - Math.Clamp(value / ceiling, 0, 1)));
                // Leave gaps for unavailable readings and pauses such as system sleep.
                if (previous is null || (sample.Uptime - previous.Value).TotalSeconds > 6)
                    path.BeginFigure(point, false, false);
                else
                    path.LineTo(point, true, false);
                previous = sample.Uptime;
            }
        }
        geometry.Freeze();
        return geometry;
    }
}
