using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataAccess.Migrations
{
    /// <summary>
    /// Rewrites FuelType, BodyType and Transmission onto one canonical English
    /// spelling. The data mixed old Azerbaijani values ("Benzin", "Avtomat")
    /// with English ones, so a filter on "Petrol" missed every car stored as
    /// "Benzin".
    /// </summary>
    /// <remarks>
    /// <para>
    /// The mapping is written out here rather than read from
    /// <c>CarFieldValues</c>: a migration must keep doing exactly what it did
    /// when it was written, whatever the app's lists say later. A test checks
    /// that the two agree today.
    /// </para>
    /// <para>
    /// Every car is included, deleted and deactivated ones too. Comparison is
    /// trimmed and case-insensitive whatever the column collation; a row is
    /// only written when its stored bytes differ from the canonical value, so
    /// " petrol " and "PETROL" are fixed and "Petrol" is left alone. Values
    /// matching no spelling here are not touched.
    /// </para>
    /// </remarks>
    public partial class NormalizeCarEnumValues : Migration
    {
        /// <summary>Column, canonical value, and every spelling (lower-case) that maps onto it.</summary>
        public static readonly (string Column, string Canonical, string[] Spellings)[] Mapping =
        [
            ("FuelType", "Petrol", ["benzin", "petrol", "gasoline"]),
            ("FuelType", "Diesel", ["dizel", "diesel"]),
            ("FuelType", "Hybrid", ["hibrid", "hybrid"]),
            ("FuelType", "Electric", ["elektrik", "electric"]),
            ("FuelType", "Gas", ["qaz", "gas", "lpg"]),

            ("BodyType", "Sedan", ["sedan"]),
            ("BodyType", "Hatchback", ["hetçbek", "hatchback"]),
            ("BodyType", "SUV", ["suv"]),
            ("BodyType", "Coupe", ["kupe", "coupe"]),
            ("BodyType", "Wagon", ["universal", "wagon"]),
            ("BodyType", "Minivan", ["minivan"]),
            ("BodyType", "Pickup", ["pikap", "pickup"]),

            ("Transmission", "Automatic", ["avtomat", "automatic"]),
            ("Transmission", "Manual", ["mexaniki", "manual"]),
            ("Transmission", "CVT", ["variator", "cvt"]),
        ];

        /// <summary>One UPDATE per canonical value.</summary>
        public static IEnumerable<string> BuildSql()
        {
            foreach (var (column, canonical, spellings) in Mapping)
            {
                var list = string.Join(", ", spellings.Select(s => $"N'{s}'"));

                // Latin1_General_CI_AS: case-insensitive, accent-sensitive, so
                // "HETÇBEK" matches "hetçbek" but "Hetcbek" does not.
                // Latin1_General_BIN2: exact bytes, so "petrol" is rewritten
                // even though a case-insensitive "<>" would call it equal.
                yield return
                    $"UPDATE [Cars] SET [{column}] = N'{canonical}' " +
                    $"WHERE LTRIM(RTRIM([{column}])) COLLATE Latin1_General_CI_AS IN ({list}) " +
                    $"AND [{column}] COLLATE Latin1_General_BIN2 <> N'{canonical}';";
            }
        }

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var sql in BuildSql())
                migrationBuilder.Sql(sql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Not reversible: "Petrol" may have been "Benzin", "Gasoline" or
            // "petrol" before, and which one is not recorded. Rolling back the
            // schema past this point keeps the canonical values, which every
            // earlier version of the app also accepts.
        }
    }
}
