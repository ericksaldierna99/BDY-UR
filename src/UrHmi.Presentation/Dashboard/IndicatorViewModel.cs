using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using UrHmi.Domain;
using UrHmi.Domain.Indicators;

namespace UrHmi.Presentation.Dashboard;

public sealed partial class IndicatorViewModel : ObservableObject
{
    public IndicatorViewModel(
        string title,
        string displayText,
        IndicatorKind kind,
        Freshness freshness,
        string freshnessCaption)
    {
        Title = title;
        DisplayText = displayText;
        Kind = kind;
        Freshness = freshness;
        FreshnessCaption = freshnessCaption;
        IsStale = freshness == Freshness.Stale;
        IsUnavailable = freshness == Freshness.Unavailable;
    }

    public string Title { get; }

    public ICommand? Command { get; set; }

    public bool IsClickable => Command is not null;

    [ObservableProperty]
    private string _displayText;

    [ObservableProperty]
    private IndicatorKind _kind;

    [ObservableProperty]
    private Freshness _freshness;

    [ObservableProperty]
    private string _freshnessCaption;

    [ObservableProperty]
    private bool _isStale;

    [ObservableProperty]
    private bool _isUnavailable;

    public static string CaptionFor(Freshness freshness) => freshness switch
    {
        Freshness.Live => string.Empty,
        Freshness.Stale => "dato no actualizado",
        Freshness.Unavailable => "sin dato",
        _ => "sin dato"
    };

    public static IndicatorViewModel Unavailable(string title) =>
        new(
            title,
            "—",
            IndicatorKind.Normal,
            Freshness.Unavailable,
            CaptionFor(Freshness.Unavailable));

    public static IndicatorViewModel Connection(string title, ChannelHealth health)
    {
        var (text, kind) = health.Link switch
        {
            LinkState.Connected => ("Connected", IndicatorKind.Normal),
            LinkState.Connecting => ("Connecting", IndicatorKind.Warning),
            LinkState.Reconnecting => ("Reconnecting", IndicatorKind.Warning),
            LinkState.Faulted => ("Faulted", IndicatorKind.Fault),
            _ => ("Disconnected", IndicatorKind.CommsLoss)
        };

        return new(title, text, kind, Freshness.Live, string.Empty);
    }

    public static IndicatorViewModel DegradedConnection(string title) =>
        new(title, "Degraded", IndicatorKind.Warning, Freshness.Live, string.Empty);

    public void Apply(string displayText, IndicatorKind kind, Freshness freshness)
    {
        DisplayText = string.IsNullOrWhiteSpace(displayText) ? "—" : displayText;
        Kind = kind;
        Freshness = freshness;
        FreshnessCaption = CaptionFor(freshness);
        IsStale = freshness == Freshness.Stale;
        IsUnavailable = freshness == Freshness.Unavailable;
    }

    public void ApplyFromConnection(ChannelHealth health)
    {
        var (text, kind) = health.Link switch
        {
            LinkState.Connected => ("Connected", IndicatorKind.Normal),
            LinkState.Connecting => ("Connecting", IndicatorKind.Warning),
            LinkState.Reconnecting => ("Reconnecting", IndicatorKind.Warning),
            LinkState.Faulted => ("Faulted", IndicatorKind.Fault),
            _ => ("Disconnected", IndicatorKind.CommsLoss)
        };

        if (!string.IsNullOrWhiteSpace(health.LastError) && health.Link == LinkState.Connected)
        {
            kind = IndicatorKind.Warning;
        }

        Apply(text, kind, Freshness.Live);
        if (!string.IsNullOrWhiteSpace(health.LastError))
        {
            FreshnessCaption = health.LastError;
        }
    }

    public void ApplyLastError(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        Kind = IndicatorKind.Warning;
        FreshnessCaption = message;
    }
}
