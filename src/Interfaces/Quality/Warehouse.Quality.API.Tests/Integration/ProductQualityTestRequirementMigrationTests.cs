using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Controllers;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Tests.Integration;

/// <summary>
/// Migration table-shape and admin bulk-endpoint integration tests for the per-product
/// quality-test requirement feature (CHG-FEAT-010 §6 / §8 Migration Plan). The
/// implementation replaced the originally-spec'd Quality:SeedRequirementsFromExistingTests
/// flag with an admin bulk endpoint, so the 3 seed-flag tests in the spec are reclassified
/// into bulk-endpoint coverage here. The migration table-shape test remains.
/// </summary>
[TestFixture]
[Category("CHG-FEAT-010")]
[Category("Integration")]
public sealed class ProductQualityTestRequirementMigrationTests : QualityApiTestBase
{
    [Test]
    public async Task AddProductQualityTestRequirements_FreshDatabase_CreatesTableAndIndexes()
    {
        // Arrange — Covers CHG-FEAT-010 §6 (migration table shape).
        // EF Core InMemory provider does not run real SQL migrations; we verify the model
        // metadata exposes the table, unique filtered index, and supporting non-unique
        // indexes as declared in QualityDbContext.

        // Act
        (string? tableName, IReadOnlyList<IIndex> indexes) = await ReadDbContextAsync(ctx =>
        {
            IEntityType entityType = ctx.Model.FindEntityType(typeof(ProductQualityTestRequirement))!;
            string? table = entityType.GetTableName();
            IReadOnlyList<IIndex> idx = entityType.GetIndexes().ToList();
            return Task.FromResult((table, idx));
        });

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            tableName.Should().Be("ProductQualityTestRequirements");
            indexes.Should().Contain(i => i.GetDatabaseName() == "UQ_ProductQualityTestRequirements_Product_Test_Active" && i.IsUnique);
            indexes.Should().Contain(i => i.GetDatabaseName() == "IX_ProductQualityTestRequirements_ProductId");
            indexes.Should().Contain(i => i.GetDatabaseName() == "IX_ProductQualityTestRequirements_QualityTestId");
        }
    }

    [Test]
    public async Task QualityTestRequirementsAdminController_Bulk_HappyPath_CreatesCartesianRows()
    {
        // Arrange — Covers CHG-FEAT-010 §8 (bulk backfill replaces seed flag).
        // Replaces spec test "AddProductQualityTestRequirements_SeedFlagTrue_PopulatesCartesianForInspectableProducts".
        QualityTest t1 = await SeedActiveNumericTestAsync(code: "QT-BULK-1");
        QualityTest t2 = await SeedActiveNumericTestAsync(code: "QT-BULK-2");
        HttpClient client = CreateAuthenticatedClient("quality-tests:update");
        BulkLinkProductQualityTestsRequest request = new()
        {
            ProductIds = new[] { 501, 502 },
            QualityTestIds = new[] { t1.Id, t2.Id },
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/admin/quality-test-requirements/bulk", request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            QualityTestRequirementsAdminController.BulkLinkResultBody? body =
                await response.Content.ReadFromJsonAsync<QualityTestRequirementsAdminController.BulkLinkResultBody>();
            body.Should().NotBeNull();
            body!.Inserted.Should().Be(4);
        }
        int rowCount = await ReadDbContextAsync(async ctx =>
            await ctx.ProductQualityTestRequirements.CountAsync(CancellationToken.None));
        rowCount.Should().Be(4);
    }

    [Test]
    public async Task QualityTestRequirementsAdminController_Bulk_PartialOverlap_SkipsExistingActivePairs()
    {
        // Arrange — Covers CHG-FEAT-010 idempotency partial overlap.
        // Replaces spec test "AddProductQualityTestRequirements_SeedFlagFalse_NoSeedRows"
        // with the equivalent runtime-controlled behavior (operators omit pre-existing pairs).
        QualityTest t1 = await SeedActiveNumericTestAsync(code: "QT-BULK-OV-1");
        QualityTest t2 = await SeedActiveNumericTestAsync(code: "QT-BULK-OV-2");
        await SeedProductTestRequirementAsync(productId: 501, qualityTestId: t1.Id);
        HttpClient client = CreateAuthenticatedClient("quality-tests:update");
        BulkLinkProductQualityTestsRequest request = new()
        {
            ProductIds = new[] { 501, 502 },
            QualityTestIds = new[] { t1.Id, t2.Id },
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/admin/quality-test-requirements/bulk", request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            QualityTestRequirementsAdminController.BulkLinkResultBody? body =
                await response.Content.ReadFromJsonAsync<QualityTestRequirementsAdminController.BulkLinkResultBody>();
            body!.Inserted.Should().Be(3);
        }
        int rowCount = await ReadDbContextAsync(async ctx =>
            await ctx.ProductQualityTestRequirements.CountAsync(CancellationToken.None));
        rowCount.Should().Be(4);
    }

    [Test]
    public async Task QualityTestRequirementsAdminController_Bulk_Idempotent_RepeatedCallInsertsZero()
    {
        // Arrange — Covers CHG-FEAT-010 §6 / B40 (idempotency: repeat call inserts 0).
        // Replaces spec test "AddProductQualityTestRequirements_SeedFlagTrue_IsIdempotent".
        QualityTest t1 = await SeedActiveNumericTestAsync(code: "QT-BULK-IDEM-1");
        HttpClient client = CreateAuthenticatedClient("quality-tests:update");
        BulkLinkProductQualityTestsRequest request = new()
        {
            ProductIds = new[] { 601 },
            QualityTestIds = new[] { t1.Id },
            RequiredOn = QualityTestRequirementScope.Both
        };
        HttpResponseMessage first = await client.PostAsJsonAsync(
            "/api/v1/admin/quality-test-requirements/bulk", request);
        first.EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage second = await client.PostAsJsonAsync(
            "/api/v1/admin/quality-test-requirements/bulk", request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            second.StatusCode.Should().Be(HttpStatusCode.OK);
            QualityTestRequirementsAdminController.BulkLinkResultBody? body =
                await second.Content.ReadFromJsonAsync<QualityTestRequirementsAdminController.BulkLinkResultBody>();
            body!.Inserted.Should().Be(0);
        }
        int rowCount = await ReadDbContextAsync(async ctx =>
            await ctx.ProductQualityTestRequirements.CountAsync(CancellationToken.None));
        rowCount.Should().Be(1);
    }
}
