namespace Entry.Dto;

/// <summary>
/// The allowed values of one car field, in their one canonical spelling.
/// </summary>
public sealed class CarFieldVocabulary
{
    private readonly Dictionary<string, string> _canonical;
    private readonly Dictionary<string, string> _anySpelling;

    public CarFieldVocabulary(string invalidMessage, params (string Canonical, string[] Legacy)[] values)
    {
        InvalidMessage = invalidMessage;
        Values = values.Select(v => v.Canonical).ToArray();

        // OrdinalIgnoreCase folds "HETÇBEK" onto "Hetçbek" too.
        _canonical = values.ToDictionary(v => v.Canonical, v => v.Canonical, StringComparer.OrdinalIgnoreCase);
        _anySpelling = new Dictionary<string, string>(_canonical, StringComparer.OrdinalIgnoreCase);
        foreach (var (canonical, legacy) in values)
            foreach (var spelling in legacy)
                _anySpelling.Add(spelling, canonical);
    }

    /// <summary>The canonical values, in display order.</summary>
    public IReadOnlyList<string> Values { get; }

    /// <summary>The 400 message for a value outside <see cref="Values"/>.</summary>
    public string InvalidMessage { get; }

    /// <summary>
    /// The canonical spelling of <paramref name="value"/> (trimmed,
    /// case-insensitive), or null when it is not one of <see cref="Values"/>.
    /// Older spellings such as "Benzin" are not accepted here.
    /// </summary>
    public string? Canonical(string? value) =>
        value is not null && _canonical.TryGetValue(value.Trim(), out var c) ? c : null;

    /// <summary>
    /// Like <see cref="Canonical"/>, but also maps the older Azerbaijani and
    /// English spellings the data used to hold ("Benzin", "Gasoline" -> "Petrol").
    /// </summary>
    public string? FromAnySpelling(string? value) =>
        value is not null && _anySpelling.TryGetValue(value.Trim(), out var c) ? c : null;

    /// <summary>Every recognised spelling and the canonical value it maps to.</summary>
    public IEnumerable<KeyValuePair<string, string>> AllSpellings => _anySpelling;
}

/// <summary>
/// The canonical spellings of the car enum fields. The frontend sends and
/// shows exactly these, the API stores exactly these, and filters, metadata
/// and the AI search parser use nothing else.
/// </summary>
public static class CarFieldValues
{
    public static readonly CarFieldVocabulary FuelType = new(
        "Yanacaq növü düzgün deyil.",
        ("Petrol", ["Benzin", "Gasoline"]),
        ("Diesel", ["Dizel"]),
        ("Hybrid", ["Hibrid"]),
        ("Electric", ["Elektrik"]),
        ("Gas", ["Qaz", "LPG"]));

    public static readonly CarFieldVocabulary BodyType = new(
        "Ban növü düzgün deyil.",
        ("Sedan", []),
        ("Hatchback", ["Hetçbek"]),
        ("SUV", []),
        ("Coupe", ["Kupe"]),
        ("Wagon", ["Universal"]),
        ("Minivan", []),
        ("Pickup", ["Pikap"]));

    public static readonly CarFieldVocabulary Transmission = new(
        "Sürətlər qutusu düzgün deyil.",
        ("Automatic", ["Avtomat"]),
        ("Manual", ["Mexaniki"]),
        ("CVT", ["Variator"]));
}
