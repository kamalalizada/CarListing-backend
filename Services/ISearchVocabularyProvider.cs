using Entry.Dto;

namespace Entry.Services;

/// <summary>
/// The values a filter is actually allowed to contain.
/// </summary>
/// <remarks>
/// Read from the listings, so a value nobody has listed is not offered. Fuel
/// type, body type and transmission are reduced to their canonical spellings
/// (see <see cref="CarFieldValues"/>), the only ones the filter matches.
/// </remarks>
public sealed record SearchVocabulary(
    IReadOnlyList<string> Brands,
    IReadOnlyList<string> Models,
    IReadOnlyList<string> FuelTypes,
    IReadOnlyList<string> BodyTypes,
    IReadOnlyList<string> Transmissions,
    IReadOnlyList<string> Cities);

public interface ISearchVocabularyProvider
{
    Task<SearchVocabulary> GetAsync(CancellationToken ct = default);
}
