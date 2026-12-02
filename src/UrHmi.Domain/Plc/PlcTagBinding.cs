namespace UrHmi.Domain.Plc;

public sealed record PlcTagBinding(
    string Key,
    string CipTag,
    string DataType,
    int Elements = 1,
    int PulseMs = 0)
{
    public bool IsMapped => !string.IsNullOrWhiteSpace(CipTag);
}
