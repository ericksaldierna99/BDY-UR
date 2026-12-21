namespace UrHmi.Tools.Jems;

/// <summary>Plain MessageBox.Show in the UI plugin. Tests record the string.</summary>
public interface IJemsPrompt
{
    void Show(string message);

    /// <summary>Large red station popup. Default is a plain Show of the same text.</summary>
    void ShowUnitNotReady() => Show(JemsViewModel.StationNotReadyPopup);
}

/// <summary>
/// UI plugin registers the MessageBox prompt at view-factory construction so
/// startup Sign In can popup without opening the JEMS page.
/// </summary>
public static class JemsPrompts
{
    public static IJemsPrompt Current { get; set; } = NullJemsPrompt.Instance;
}

internal sealed class NullJemsPrompt : IJemsPrompt
{
    public static readonly NullJemsPrompt Instance = new();

    public void Show(string message) => _ = message;
}
