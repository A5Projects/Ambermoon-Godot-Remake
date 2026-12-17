using System;

// Both campaigns use the same record IDs for different definitions.
internal sealed class EditionResource<T>(Func<T> load)
{
    readonly Lazy<T> _original=new(load);
    readonly Lazy<T> _advanced=new(load);
    readonly Lazy<T> _german=new(load);
    internal T Value => (CampaignEdition.German ? _german : CampaignEdition.Advanced ? _advanced : _original).Value;
}
