namespace UrHmi.Tools.Jems;

/// <summary>Plain MessageBox.Show in the UI plugin. Tests record the string.</summary>
public interface IJemsPrompt
{
    void Show(string message);
}

internal sealed class NullJemsPrompt : IJemsPrompt
{
    public static readonly NullJemsPrompt Instance = new();

    public void Show(string message) => _ = message;
}
