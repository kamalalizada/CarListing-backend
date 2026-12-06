namespace Entry.Services;

/// <summary>
/// The other words a buyer may type for a canonical value.
/// </summary>
/// <remarks>
/// <para>
/// Listings store one English spelling (see <see cref="Entry.Dto.CarFieldValues"/>),
/// but buyers type "dizel" as readily as "diesel". The bridge between the
/// languages does not exist in the data and has to be stated; without it the
/// word survives as free text and the search looks for a string no listing
/// contains.
/// </para>
/// <para>
/// Shared by both halves of the pipeline so they cannot disagree: the rule
/// parser uses it to recognise a value, and <see cref="AiFilterReader"/> uses
/// it to confirm that a value the model chose was really named. Only
/// equivalents belong here — never a near-enough substitute, which is the very
/// thing the reader's check exists to reject.
/// </para>
/// </remarks>
public static class SearchSynonyms
{
    private static readonly Dictionary<string, string[]> ByValue = new(StringComparer.OrdinalIgnoreCase)
    {
        // "gas" is not here: it is the canonical name of the LPG value.
        ["Petrol"] = ["benzin", "gasoline"],
        ["Diesel"] = ["dizel"],
        ["Hybrid"] = ["hibrid"],
        ["Electric"] = ["elektrik", "ev"],
        ["Gas"] = ["qaz", "lpg"],
        ["Automatic"] = ["avtomat", "auto", "avtomatik"],
        ["Manual"] = ["mexaniki", "stick", "mexanika"],
        ["CVT"] = ["variator"],
        ["Hatchback"] = ["hetçbek", "hatch", "hetcbek"],
        ["Sedan"] = ["saloon"],
        ["SUV"] = ["crossover", "krossover", "jeep", "cip"],
        ["Coupe"] = ["kupe"],
        ["Wagon"] = ["universal", "estate"],
        ["Minivan"] = ["miniven", "van"],
        ["Pickup"] = ["pikap", "pick-up", "truck"],
    };

    /// <summary>
    /// Other spellings of <paramref name="value"/>, or empty when it has none.
    /// </summary>
    public static IReadOnlyList<string> For(string value) =>
        ByValue.TryGetValue(value, out var equivalents) ? equivalents : [];
}
