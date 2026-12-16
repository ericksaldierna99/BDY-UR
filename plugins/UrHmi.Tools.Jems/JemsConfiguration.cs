namespace UrHmi.Tools.Jems;

public sealed record JemsConfiguration(string User, string Password)
{
    public const string FileName = "jems.json";

    public static JemsConfiguration CreateDefault() => new(string.Empty, string.Empty);

    public IReadOnlyList<string> Validate() => [];
}
