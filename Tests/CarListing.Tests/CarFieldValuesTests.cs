using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Business.Concrete;
using DataAccess.Migrations;
using Entry.Concrete;
using Entry.Data;
using Entry.Dto;
using Entry.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CarListing.Tests;

/// <summary>The canonical spellings of fuelType, bodyType and transmission.</summary>
public class CarFieldValuesTests
{
    // ---- mapping ------------------------------------------------------------

    [Theory]
    [InlineData("Petrol", "Petrol")]
    [InlineData("  petrol ", "Petrol")]
    [InlineData("PETROL", "Petrol")]
    [InlineData("dIeSeL", "Diesel")]
    [InlineData("gas", "Gas")]
    [InlineData(" electric", "Electric")]
    [InlineData("hybrid  ", "Hybrid")]
    public void FuelType_Canonical_IsTrimmedAndCaseInsensitive(string input, string expected) =>
        Assert.Equal(expected, CarFieldValues.FuelType.Canonical(input));

    [Theory]
    [InlineData("suv", "SUV")]
    [InlineData(" Hatchback ", "Hatchback")]
    [InlineData("WAGON", "Wagon")]
    [InlineData("minivan", "Minivan")]
    [InlineData("pickup", "Pickup")]
    [InlineData("coupe", "Coupe")]
    [InlineData("sedan", "Sedan")]
    public void BodyType_Canonical_IsTrimmedAndCaseInsensitive(string input, string expected) =>
        Assert.Equal(expected, CarFieldValues.BodyType.Canonical(input));

    [Theory]
    [InlineData("cvt", "CVT")]
    [InlineData(" automatic ", "Automatic")]
    [InlineData("MANUAL", "Manual")]
    public void Transmission_Canonical_IsTrimmedAndCaseInsensitive(string input, string expected) =>
        Assert.Equal(expected, CarFieldValues.Transmission.Canonical(input));

    [Theory]
    [InlineData("Benzin")]   // an old spelling is not an accepted input
    [InlineData("Diesel fuel")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Canonical_RejectsAnythingElse(string? input) =>
        Assert.Null(CarFieldValues.FuelType.Canonical(input));

    [Theory]
    [InlineData("fuel", " BENZIN ", "Petrol")]
    [InlineData("fuel", "gasoline", "Petrol")]
    [InlineData("fuel", "Dizel", "Diesel")]
    [InlineData("fuel", "hibrid", "Hybrid")]
    [InlineData("fuel", "ELEKTRIK", "Electric")]
    [InlineData("fuel", "Qaz", "Gas")]
    [InlineData("fuel", "lpg", "Gas")]
    [InlineData("body", "Hetçbek", "Hatchback")]
    [InlineData("body", " HETÇBEK", "Hatchback")]
    [InlineData("body", "kupe", "Coupe")]
    [InlineData("body", "Universal", "Wagon")]
    [InlineData("body", "PIKAP ", "Pickup")]
    [InlineData("transmission", "avtomat", "Automatic")]
    [InlineData("transmission", "Mexaniki", "Manual")]
    [InlineData("transmission", " VARIATOR ", "CVT")]
    public void FromAnySpelling_MapsTheOldSpellings(string field, string input, string expected) =>
        Assert.Equal(expected, Field(field).FromAnySpelling(input));

    [Theory]
    [InlineData("body", "Miniven")]   // not in the agreed list
    [InlineData("body", "Hetcbek")]   // accent-sensitive, like the migration
    [InlineData("fuel", "asd")]
    public void FromAnySpelling_LeavesUnknownValuesAlone(string field, string input) =>
        Assert.Null(Field(field).FromAnySpelling(input));

    // ---- the migration ------------------------------------------------------

    [Fact]
    public void Migration_MapsExactlyTheSpellingsTheAppKnows()
    {
        // The migration carries its own frozen copy of the mapping. Today it
        // must agree with CarFieldValues in both directions.
        var fromMigration = NormalizeCarEnumValues.Mapping
            .SelectMany(m => m.Spellings.Select(s => (m.Column, Spelling: s, m.Canonical)))
            .ToHashSet();

        var fromApp = new[] { ("FuelType", CarFieldValues.FuelType), ("BodyType", CarFieldValues.BodyType), ("Transmission", CarFieldValues.Transmission) }
            .SelectMany(f => f.Item2.AllSpellings.Select(kv => (Column: f.Item1, Spelling: kv.Key.ToLowerInvariant(), Canonical: kv.Value)))
            .ToHashSet();

        Assert.Equal(fromApp.OrderBy(x => x.ToString()), fromMigration.OrderBy(x => x.ToString()));
    }

    [Fact]
    public void Migration_CoversEveryCanonicalValue()
    {
        var canonical = NormalizeCarEnumValues.Mapping.Select(m => m.Canonical).ToList();

        Assert.Equal(
            CarFieldValues.FuelType.Values.Concat(CarFieldValues.BodyType.Values).Concat(CarFieldValues.Transmission.Values),
            canonical);
    }

    [Fact]
    public void Migration_ComparesTrimmedCaseInsensitive_AndWritesOnlyWhenTheBytesDiffer()
    {
        var sql = NormalizeCarEnumValues.BuildSql().ToList();

        Assert.Equal(15, sql.Count);
        Assert.All(sql, s =>
        {
            Assert.Contains("LTRIM(RTRIM(", s);
            Assert.Contains("COLLATE Latin1_General_CI_AS IN (", s);
            Assert.Contains("COLLATE Latin1_General_BIN2 <>", s);
            Assert.DoesNotContain("IsActive", s);    // deleted and deactivated cars too
            Assert.DoesNotContain("DeletedAt", s);
        });
        Assert.Contains(sql, s => s.Contains("SET [BodyType] = N'Hatchback'") && s.Contains("N'hetçbek'"));
    }

    // ---- create / update ----------------------------------------------------

    [Fact]
    public async Task Create_StoresTheCanonicalSpelling()
    {
        await using var factory = await CreateSeededFactory();
        using var client = ClientFor(factory);

        var response = await client.PostAsJsonAsync("/api/cars", NewCarBody(" petrol ", "suv", "AUTOMATIC"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<IdBody>())!.Id;
        var car = await ReadCar(factory, id);
        Assert.Equal(("Petrol", "SUV", "Automatic"), (car.FuelType, car.BodyType, car.Transmission));
    }

    [Fact]
    public async Task Update_StoresTheCanonicalSpelling()
    {
        await using var factory = await CreateSeededFactory();
        using var client = ClientFor(factory);

        var response = await client.PutAsJsonAsync("/api/cars/1", NewCarBody("ELECTRIC", " hatchback", "cvt"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var car = await ReadCar(factory, 1);
        Assert.Equal(("Electric", "Hatchback", "CVT"), (car.FuelType, car.BodyType, car.Transmission));
    }

    [Theory]
    [InlineData("Benzin", "Sedan", "Automatic", "Yanacaq növü düzgün deyil.")]
    [InlineData("Petrol", "Kupe", "Automatic", "Ban növü düzgün deyil.")]
    [InlineData("Petrol", "Sedan", "Robot", "Sürətlər qutusu düzgün deyil.")]
    [InlineData("Steam", "Boat", "Robot", "Yanacaq növü düzgün deyil.")]   // first bad field in form order
    public async Task Create_UnknownValue_Is400WithMessage_AndCreatesNothing(string fuel, string body, string transmission, string message)
    {
        await using var factory = await CreateSeededFactory();
        using var client = ClientFor(factory);

        var response = await client.PostAsJsonAsync("/api/cars", NewCarBody(fuel, body, transmission));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(message, (await response.Content.ReadFromJsonAsync<MessageResponseDto>())!.Message);
        Assert.Equal(1, await CountCars(factory));
    }

    [Fact]
    public async Task Update_UnknownValue_Is400WithMessage_AndChangesNothing()
    {
        await using var factory = await CreateSeededFactory();
        using var client = ClientFor(factory);

        var response = await client.PutAsJsonAsync("/api/cars/1", NewCarBody("Petrol", "Sedan", "Avtomat"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Sürətlər qutusu düzgün deyil.", (await response.Content.ReadFromJsonAsync<MessageResponseDto>())!.Message);
        Assert.Equal("Seeded", (await ReadCar(factory, 1)).Title);
    }

    // ---- filter, metadata, AI search ---------------------------------------

    [Theory]
    [InlineData("fuelType=petrol")]
    [InlineData("fuelType=%20PETROL%20")]
    [InlineData("bodyType=sedan")]
    [InlineData("transmission=automatic")]
    public async Task Filter_MatchesCaseInsensitively(string query)
    {
        await using var factory = await CreateSeededFactory();
        using var client = factory.CreateClient();

        var page = await client.GetFromJsonAsync<PagedResultDto<CarListItemDto>>($"/api/cars?{query}");

        Assert.Equal(1, Assert.Single(page!.Items).Id);
    }

    [Fact]
    public async Task Metadata_HasCanonicalValuesOnly_WithoutDuplicates()
    {
        await using var factory = await CreateSeededFactory(extra: db =>
        {
            // Variants that must collapse onto one entry, a stray old spelling
            // and junk that must not appear at all.
            db.Cars.AddRange(
                NewCar(2, "petrol", "SEDAN", "automatic"),
                NewCar(3, " Petrol ", "sedan ", " Automatic"),
                NewCar(4, "Benzin", "Hetçbek", "Avtomat"),
                NewCar(5, "asd", "mkfjfjf", "jfdjdfhj"),
                NewCar(6, "Diesel", "SUV", "Manual"));
        });
        using var client = factory.CreateClient();

        var metadata = await client.GetFromJsonAsync<CarMetadataDto>("/api/cars/metadata");

        Assert.Equal(["Diesel", "Petrol"], metadata!.FuelTypes);
        Assert.Equal(["Sedan", "SUV"], metadata.BodyTypes);
        Assert.Equal(["Automatic", "Manual"], metadata.Transmissions);
    }

    [Theory]
    [InlineData("dizel avtomat hetçbek", "Diesel", "Hatchback", "Automatic")]
    [InlineData("diesel automatic hatchback", "Diesel", "Hatchback", "Automatic")]
    [InlineData("benzin mexaniki universal", "Petrol", "Wagon", "Manual")]
    public async Task AiSearch_ReturnsCanonicalSpellings(string query, string fuel, string body, string transmission)
    {
        await using var factory = await CreateSeededFactory(extra: db =>
        {
            db.Cars.AddRange(
                NewCar(2, "Diesel", "Hatchback", "Automatic"),
                NewCar(3, "Petrol", "Wagon", "Manual"),
                // A stray old value must not leak into the vocabulary.
                NewCar(4, "Benzin", "Universal", "Mexaniki"));
        });
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/cars/ai-search/parse", new AiSearchRequestDto { Query = query });
        var result = await response.Content.ReadFromJsonAsync<AiSearchResultDto>();

        Assert.Equal((fuel, body, transmission), (result!.Filter.FuelType, result.Filter.BodyType, result.Filter.Transmission));
    }

    [Fact]
    public void FallbackRuleParser_ReturnsCanonicalSpellings()
    {
        var result = RuleBasedAiSearchParserService.Parse(new AiSearchRequestDto { Query = "dizel variator universal" });

        Assert.Equal(("Diesel", "Wagon", "CVT"), (result.Filter.FuelType, result.Filter.BodyType, result.Filter.Transmission));
    }

    // ---- setup --------------------------------------------------------------

    private sealed record IdBody(int Id);

    private static CarFieldVocabulary Field(string name) => name switch
    {
        "fuel" => CarFieldValues.FuelType,
        "body" => CarFieldValues.BodyType,
        _ => CarFieldValues.Transmission,
    };

    private static async Task<CarListingApiFactory> CreateSeededFactory(Action<AppDbContext>? extra = null)
    {
        var factory = new CarListingApiFactory();
        await factory.SeedAsync(db =>
        {
            db.Users.Add(new User { Id = 1, Username = "seller", Email = "seller@test.local", PasswordHash = "hash", Role = "User" });
            var car = NewCar(1, "Petrol", "Sedan", "Automatic");
            car.Title = "Seeded";
            db.Cars.Add(car);
            extra?.Invoke(db);
            return Task.CompletedTask;
        });
        return factory;
    }

    private static HttpClient ClientFor(CarListingApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var token = scope.ServiceProvider.GetRequiredService<TokenService>().CreateToken(
            new User { Id = 1, Username = "seller", Email = "seller@test.local", PasswordHash = "hash", Role = "User" });

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<Car> ReadCar(CarListingApiFactory factory, int id)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Cars.AsNoTracking().SingleAsync(c => c.Id == id);
    }

    private static async Task<int> CountCars(CarListingApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Cars.CountAsync();
    }

    private static object NewCarBody(string fuel, string body, string transmission) => new
    {
        title = "Toyota Camry",
        brand = "Toyota",
        model = "Camry",
        year = 2020,
        price = 15_000,
        mileage = 80_000,
        fuelType = fuel,
        bodyType = body,
        transmission,
        engine = "2.0",
        city = "Baku",
        contactPhone = "+994501234567",
    };

    private static Car NewCar(int id, string fuel, string body, string transmission) => new()
    {
        Id = id,
        Title = $"Car {id}",
        Brand = "Toyota",
        Model = "Camry",
        Year = 2020,
        Price = 15_000,
        Mileage = 80_000,
        FuelType = fuel,
        BodyType = body,
        Transmission = transmission,
        Engine = "2.0",
        City = "Baku",
        ContactPhone = "+994501234567",
        UserId = 1,
        IsActive = true,
        CreatedAt = DateTime.UtcNow.AddMinutes(-id)
    };
}
