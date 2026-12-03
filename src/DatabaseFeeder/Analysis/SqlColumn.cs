namespace DatabaseFeeder;

internal sealed record SqlColumn(string Type, short Length, byte Precision, byte Scale, bool Nullable, bool Identity, bool Computed, bool Default)
{
    public bool Generated => Identity || Computed || Type == "timestamp";
    public bool CanOmit => Nullable || Generated || Default;
}
