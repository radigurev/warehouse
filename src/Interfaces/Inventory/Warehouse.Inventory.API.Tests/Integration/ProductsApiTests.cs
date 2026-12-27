using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.DBModel.Models;

namespace Warehouse.Inventory.API.Tests.Integration;

/// <summary>
/// Covers products, categories, units, bills of materials, accessories and substitutes over HTTP.
/// </summary>
[TestFixture]
[Category("SDD-INV-001")]
public sealed class ProductsApiTests : InventoryApiTestBase
{
    private const string Products = "/api/v1/products";
    private const string Categories = "/api/v1/product-categories";
    private const string Units = "/api/v1/units-of-measure";
    private const string Boms = "/api/v1/bom";

    [Test]
    public async Task Product_ChangeDeactivateReactivate_ReadAndSearchFollow()
    {
        // Arrange
        await SeedAsync(new UnitOfMeasure { Id = 11, Code = "PCS", Name = "Pieces" }, new ProductCategory { Id = 21, Name = "Raw Materials" });
        HttpClient client = CreateAuthenticatedClient("products:all");
        JsonNode product = await CreateAsync(client, Products, new { code = "PROD-001", name = "Steel Sheet 2mm", categoryId = 21, unitOfMeasureId = 11 });
        string url = $"{Products}/{product["id"]}";
        string search = $"{Products}?name=Sheet&code=PROD&categoryId=21";

        // Act
        HttpResponseMessage changed = await client.PutAsJsonAsync(url, new { name = "Steel Sheet 3mm", categoryId = 21, unitOfMeasureId = 11 });
        JsonNode found = await ReadJsonAsync(await client.GetAsync(search));
        HttpResponseMessage deactivated = await client.DeleteAsync(url);
        HttpResponseMessage hidden = await client.GetAsync(url);
        JsonNode notFound = await ReadJsonAsync(await client.GetAsync(search));
        HttpResponseMessage reactivated = await client.PostAsync($"{url}/reactivate", null);
        JsonNode visible = await ReadJsonAsync(await client.GetAsync(url));

        // Assert
        await AssertProblemAsync(hidden, HttpStatusCode.NotFound, "PRODUCT_NOT_FOUND");
        Assert.Multiple(() =>
        {
            Assert.That((string?)product["categoryName"], Is.EqualTo("Raw Materials"));
            Assert.That((string?)product["unitOfMeasureName"], Is.EqualTo("Pieces"));
            Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((string?)found["items"]![0]!["name"], Is.EqualTo("Steel Sheet 3mm"));
            Assert.That(deactivated.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((int?)notFound["totalCount"], Is.Zero);
            Assert.That(reactivated.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((bool?)visible["isActive"], Is.True);
        });
    }

    [Test]
    public async Task SearchProducts_SortedAndPaged_ReturnsRequestedPage()
    {
        // Arrange
        await SeedAsync(
            NewProduct(101, "PROD-001", "Steel Sheet 2mm"),
            NewProduct(102, "PROD-002", "Aluminium Rod 10mm"),
            NewProduct(114, "PROD-014", "Stainless Bolt M8x30"));
        HttpClient client = CreateAuthenticatedClient("products:read");

        // Act
        JsonNode byName = await ReadJsonAsync(await client.GetAsync($"{Products}?page=2&pageSize=1"));
        JsonNode byCodeDescending = await ReadJsonAsync(await client.GetAsync($"{Products}?sortBy=code&sortDescending=true&page=2&pageSize=1"));

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That((int?)byName["totalCount"], Is.EqualTo(3));
            Assert.That(byName["items"]!.AsArray().Select(product => (string?)product!["code"]), Is.EqualTo(new[] { "PROD-014" }));
            Assert.That(byCodeDescending["items"]!.AsArray().Select(product => (string?)product!["code"]), Is.EqualTo(new[] { "PROD-002" }));
        });
    }

    [Test]
    public async Task Category_RenameThenDelete_ListFollowsAndParentIsProtected()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("product-categories:all");
        JsonNode parent = await CreateAsync(client, Categories, new { name = "Raw Materials" });
        JsonNode child = await CreateAsync(client, Categories, new { name = "Chemical", parentCategoryId = parent["id"] });
        string url = $"{Categories}/{child["id"]}";
        JsonNode created = await ReadJsonAsync(await client.GetAsync(Categories));
        JsonNode cached = await ReadJsonAsync(await client.GetAsync(Categories));

        // Act
        HttpResponseMessage parentDeleted = await client.DeleteAsync($"{Categories}/{parent["id"]}");
        HttpResponseMessage changed = await client.PutAsJsonAsync(url, new { name = "Chemicals", parentCategoryId = parent["id"] });
        JsonNode renamed = await ReadJsonAsync(await client.GetAsync(Categories));
        HttpResponseMessage deleted = await client.DeleteAsync(url);
        JsonNode left = await ReadJsonAsync(await client.GetAsync(Categories));

        // Assert
        await AssertProblemAsync(parentDeleted, HttpStatusCode.Conflict, "CATEGORY_HAS_CHILDREN");
        await AssertProblemAsync(await client.GetAsync(url), HttpStatusCode.NotFound, "CATEGORY_NOT_FOUND");
        Assert.Multiple(() =>
        {
            Assert.That((string?)child["parentCategoryName"], Is.EqualTo("Raw Materials"));
            Assert.That((string?)created["items"]![0]!["name"], Is.EqualTo("Chemical"));
            Assert.That(cached.ToJsonString(), Is.EqualTo(created.ToJsonString()));
            Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((string?)renamed["items"]![0]!["name"], Is.EqualTo("Chemicals"));
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((int?)left["totalCount"], Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Unit_RenameThenDelete_ListFollows()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("units-of-measure:all");
        JsonNode unit = await CreateAsync(client, Units, new { code = "ROLL", name = "Roll" });
        string url = $"{Units}/{unit["id"]}";
        JsonNode created = await ReadJsonAsync(await client.GetAsync(Units));
        JsonNode cached = await ReadJsonAsync(await client.GetAsync(Units));

        // Act
        HttpResponseMessage changed = await client.PutAsJsonAsync(url, new { name = "Rolls" });
        JsonNode renamed = await ReadJsonAsync(await client.GetAsync(Units));
        HttpResponseMessage deleted = await client.DeleteAsync(url);
        JsonNode left = await ReadJsonAsync(await client.GetAsync(Units));

        // Assert
        await AssertProblemAsync(await client.GetAsync(url), HttpStatusCode.NotFound, "UNIT_NOT_FOUND");
        Assert.Multiple(() =>
        {
            Assert.That((string?)created["items"]![0]!["name"], Is.EqualTo("Roll"));
            Assert.That(cached.ToJsonString(), Is.EqualTo(created.ToJsonString()));
            Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((string?)renamed["items"]![0]!["code"], Is.EqualTo("ROLL"));
            Assert.That((string?)renamed["items"]![0]!["name"], Is.EqualTo("Rolls"));
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((int?)left["totalCount"], Is.Zero);
        });
    }

    [Test]
    public async Task Bom_ChangeLinesThenDelete_ReadFollowsAndWrongLinesAreRefused()
    {
        // Arrange
        await SeedAsync(
            NewProduct(120, "PROD-020", "Control Panel CP-100"),
            NewProduct(105, "PROD-005", "Circuit Board PCB-X1"),
            NewProduct(115, "PROD-015", "Sensor Module SM-200"));
        HttpClient client = CreateAuthenticatedClient("bom:all");
        object request = new { parentProductId = 120, name = "CP-100", lines = new[] { new { childProductId = 105, quantity = 1m } } };
        JsonNode bom = await CreateAsync(client, Boms, request);
        string url = $"{Boms}/{bom["id"]}";
        string boardLine = $"{url}/lines/{bom["lines"]![0]!["id"]}";

        // Act
        HttpResponseMessage secondBom = await client.PostAsJsonAsync(Boms, request);
        HttpResponseMessage ownComponent = await client.PostAsJsonAsync($"{url}/lines", new { childProductId = 120, quantity = 1m });
        HttpResponseMessage renamed = await client.PutAsJsonAsync(url, new { name = "Control Panel CP-100 Assembly" });
        HttpResponseMessage lineAdded = await client.PostAsJsonAsync($"{url}/lines", new { childProductId = 115, quantity = 2m });
        HttpResponseMessage lineRemoved = await client.DeleteAsync(boardLine);
        HttpResponseMessage lineRemovedAgain = await client.DeleteAsync(boardLine);
        JsonNode boms = await ReadJsonAsync(await client.GetAsync($"{Boms}/by-product/120"));
        HttpResponseMessage deleted = await client.DeleteAsync(url);

        // Assert
        await AssertProblemAsync(secondBom, HttpStatusCode.Conflict, "BOM_ALREADY_EXISTS");
        await AssertProblemAsync(ownComponent, HttpStatusCode.BadRequest, "BOM_SELF_REFERENCE");
        await AssertProblemAsync(lineRemovedAgain, HttpStatusCode.NotFound, "BOM_LINE_NOT_FOUND");
        await AssertProblemAsync(await client.GetAsync(url), HttpStatusCode.NotFound, "BOM_NOT_FOUND");
        JsonNode line = boms[0]!["lines"]!.AsArray().Single()!;
        Assert.Multiple(() =>
        {
            Assert.That((string?)bom["lines"]![0]!["childProductName"], Is.EqualTo("Circuit Board PCB-X1"));
            Assert.That(renamed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(lineAdded.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(lineRemoved.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((string?)boms[0]!["name"], Is.EqualTo("Control Panel CP-100 Assembly"));
            Assert.That((int?)line["childProductId"], Is.EqualTo(115));
            Assert.That((decimal?)line["quantity"], Is.EqualTo(2m));
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        });
    }

    [TestCase("product-accessories", "accessoryProductId", "accessoryProductName", "DUPLICATE_ACCESSORY", "ACCESSORY_NOT_FOUND")]
    [TestCase("product-substitutes", "substituteProductId", "substituteProductName", "DUPLICATE_SUBSTITUTE", "SUBSTITUTE_NOT_FOUND")]
    public async Task ProductLink_CreateThenDelete_ListFollows(string resource, string linkedId, string linkedName, string duplicateCode, string missingCode)
    {
        // Arrange
        await SeedAsync(NewProduct(101, "PROD-001", "Steel Sheet 2mm"), NewProduct(126, "PROD-026", "Steel Sheet 3mm"));
        HttpClient client = CreateAuthenticatedClient($"{resource}:all");
        string route = $"/api/v1/{resource}";
        Dictionary<string, int> link = new() { ["productId"] = 101, [linkedId] = 126 };
        JsonNode links = await CreateAsync(client, route, link);
        string url = $"{route}/{links[0]!["id"]}";

        // Act
        HttpResponseMessage duplicate = await client.PostAsJsonAsync(route, link);
        HttpResponseMessage deleted = await client.DeleteAsync(url);
        HttpResponseMessage deletedAgain = await client.DeleteAsync(url);

        // Assert
        await AssertProblemAsync(duplicate, HttpStatusCode.Conflict, duplicateCode);
        await AssertProblemAsync(deletedAgain, HttpStatusCode.NotFound, missingCode);
        Assert.Multiple(() =>
        {
            Assert.That((string?)links[0]![linkedName], Is.EqualTo("Steel Sheet 3mm"));
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        });
    }

    [Test]
    [Category("SDD-AUTH-001")]
    public async Task CreateProduct_NoTokenOrNoPermission_IsRefused()
    {
        // Arrange
        object request = new { code = "PROD-001", name = "Steel Sheet 2mm", unitOfMeasureId = 11 };

        // Act
        HttpResponseMessage noToken = await CreateClient().PostAsJsonAsync(Products, request);
        HttpResponseMessage noPermission = await CreateAuthenticatedClient("products:read").PostAsJsonAsync(Products, request);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(noToken.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(noPermission.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        });
    }
}
