namespace Idefix.Core.Settings;

public sealed record ModelListing(IReadOnlyList<string> Models, Uri Endpoint)
{
    public bool HasRetired(string model) =>
        !string.IsNullOrWhiteSpace(model) && this.Models.Count > 0 && !this.Models.Contains(model.Trim(), StringComparer.Ordinal);
}
