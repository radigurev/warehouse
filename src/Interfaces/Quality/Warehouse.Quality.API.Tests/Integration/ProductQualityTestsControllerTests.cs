using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Tests.Integration;

/// <summary>
/// Integration tests for <c>ProductQualityTestsController</c>. Covers CHG-FEAT-010 §2.1, §2.2, §2.3.
/// </summary>
[TestFixture]
[Category("CHG-FEAT-010")]
[Category("Integration")]
public sealed class ProductQualityTestsControllerTests : QualityApiTestBase
{
    private const int DefaultProductId = 101;

    private void ConfigureProductLookupSuccess(int productId = DefaultProductId)
    {
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(BuildStubProduct(productId, requiresBatchTracking: false, requiresInspection: true)));
    }

    private void ConfigureProductLookupNotFound(int productId)
    {
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Failure("PRODUCT_NOT_FOUND", "Not found in stub Inventory.", 404));
    }

    [Test]
    public async Task ProductQualityTestsController_LinkAsync_Valid_Returns201()
    {
        // Arrange — Covers CHG-FEAT-010 B5.
        ConfigureProductLookupSuccess();
        QualityTest test = await SeedActiveNumericTestAsync(code: "QT-CTRL-LINK-1");
        HttpClient client = CreateAuthenticatedClient("quality-tests:update");
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = test.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/products/{DefaultProductId}/quality-tests", request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            ProductQualityTestRequirementDto? dto = await response.Content.ReadFromJsonAsync<ProductQualityTestRequirementDto>();
            dto.Should().NotBeNull();
            dto!.ProductId.Should().Be(DefaultProductId);
            dto.QualityTestId.Should().Be(test.Id);
            dto.IsActive.Should().BeTrue();
        }
    }

    [Test]
    public async Task ProductQualityTestsController_LinkAsync_ProductNotFound_Returns400()
    {
        // Arrange — Covers CHG-FEAT-010 B3 / E1.
        ConfigureProductLookupNotFound(productId: 9001);
        QualityTest test = await SeedActiveNumericTestAsync(code: "QT-CTRL-NOPROD-1");
        HttpClient client = CreateAuthenticatedClient("quality-tests:update");
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = test.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/products/9001/quality-tests", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task ProductQualityTestsController_LinkAsync_DraftTest_Returns409()
    {
        // Arrange — Covers CHG-FEAT-010 B29 / E3.
        ConfigureProductLookupSuccess();
        QualityTest draft = await SeedQualityTestAsync(
            code: "QT-CTRL-DRAFT-1",
            measurementKind: QualityMeasurementKind.Numeric,
            acceptanceCriteriaJson: "{\"min\":0,\"max\":10}",
            status: QualityTestStatus.Draft);
        HttpClient client = CreateAuthenticatedClient("quality-tests:update");
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = draft.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/products/{DefaultProductId}/quality-tests", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task ProductQualityTestsController_LinkAsync_DuplicateActive_Returns409()
    {
        // Arrange — Covers CHG-FEAT-010 B6 / E4.
        ConfigureProductLookupSuccess();
        QualityTest test = await SeedActiveNumericTestAsync(code: "QT-CTRL-DUP-1");
        HttpClient client = CreateAuthenticatedClient("quality-tests:update");
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = test.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };
        HttpResponseMessage first = await client.PostAsJsonAsync(
            $"/api/v1/products/{DefaultProductId}/quality-tests", request);
        first.EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/products/{DefaultProductId}/quality-tests", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task ProductQualityTestsController_LinkAsync_RelinkSoftDeleted_Returns200()
    {
        // Arrange — Covers CHG-FEAT-010 B7.
        ConfigureProductLookupSuccess();
        QualityTest test = await SeedActiveNumericTestAsync(code: "QT-CTRL-RELINK-1");
        await SeedProductTestRequirementAsync(
            productId: DefaultProductId,
            qualityTestId: test.Id,
            requiredOn: QualityTestRequirementScope.GoodsReceipt,
            isActive: false);
        HttpClient client = CreateAuthenticatedClient("quality-tests:update");
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = test.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/products/{DefaultProductId}/quality-tests", request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            ProductQualityTestRequirementDto? dto = await response.Content.ReadFromJsonAsync<ProductQualityTestRequirementDto>();
            dto.Should().NotBeNull();
            dto!.IsActive.Should().BeTrue();
            dto.RequiredOn.Should().Be(QualityTestRequirementScope.Both);
        }
    }

    [Test]
    public async Task ProductQualityTestsController_LinkAsync_WithoutUpdatePermission_Returns403()
    {
        // Arrange — Covers CHG-FEAT-010 V11 / E7.
        ConfigureProductLookupSuccess();
        QualityTest test = await SeedActiveNumericTestAsync(code: "QT-CTRL-NOPERM-1");
        HttpClient client = CreateAuthenticatedClient("quality-tests:read");
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = test.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/products/{DefaultProductId}/quality-tests", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ProductQualityTestsController_UnlinkAsync_Existing_Returns204()
    {
        // Arrange — Covers CHG-FEAT-010 B12 / B14.
        QualityTest test = await SeedActiveNumericTestAsync(code: "QT-CTRL-UNL-1");
        await SeedProductTestRequirementAsync(productId: DefaultProductId, qualityTestId: test.Id);
        HttpClient client = CreateAuthenticatedClient("quality-tests:update");

        // Act
        HttpResponseMessage response = await client.DeleteAsync(
            $"/api/v1/products/{DefaultProductId}/quality-tests/{test.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        bool stillActive = await ReadDbContextAsync(async ctx =>
            await ctx.ProductQualityTestRequirements.AnyAsync(r => r.QualityTestId == test.Id && r.IsActive, CancellationToken.None));
        stillActive.Should().BeFalse();
    }

    [Test]
    public async Task ProductQualityTestsController_UnlinkAsync_NoRow_Returns404()
    {
        // Arrange — Covers CHG-FEAT-010 B11 / E6.
        QualityTest test = await SeedActiveNumericTestAsync(code: "QT-CTRL-UNL-404");
        HttpClient client = CreateAuthenticatedClient("quality-tests:update");

        // Act
        HttpResponseMessage response = await client.DeleteAsync(
            $"/api/v1/products/{DefaultProductId}/quality-tests/{test.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ProductQualityTestsController_UnlinkAsync_WithoutUpdatePermission_Returns403()
    {
        // Arrange — Covers CHG-FEAT-010 V11 / E7.
        QualityTest test = await SeedActiveNumericTestAsync(code: "QT-CTRL-UNL-NOPERM");
        await SeedProductTestRequirementAsync(productId: DefaultProductId, qualityTestId: test.Id);
        HttpClient client = CreateAuthenticatedClient("quality-tests:read");

        // Act
        HttpResponseMessage response = await client.DeleteAsync(
            $"/api/v1/products/{DefaultProductId}/quality-tests/{test.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ProductQualityTestsController_ListAsync_DefaultExcludesInactive_Returns200()
    {
        // Arrange — Covers CHG-FEAT-010 B19.
        QualityTest active = await SeedActiveNumericTestAsync(code: "QT-CTRL-LIST-A");
        QualityTest inactive = await SeedActiveNumericTestAsync(code: "QT-CTRL-LIST-B");
        await SeedProductTestRequirementAsync(productId: DefaultProductId, qualityTestId: active.Id);
        await SeedProductTestRequirementAsync(productId: DefaultProductId, qualityTestId: inactive.Id, isActive: false);
        HttpClient client = CreateAuthenticatedClient("quality-tests:read");

        // Act
        HttpResponseMessage response = await client.GetAsync($"/api/v1/products/{DefaultProductId}/quality-tests");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            ProductQualityTestRequirementDto[]? items = await response.Content.ReadFromJsonAsync<ProductQualityTestRequirementDto[]>();
            items.Should().NotBeNull();
            items!.Length.Should().Be(1);
            items.Single().QualityTestId.Should().Be(active.Id);
        }
    }

    [Test]
    public async Task ProductQualityTestsController_ListAsync_IncludeInactiveTrue_Returns200WithAll()
    {
        // Arrange — Covers CHG-FEAT-010 B19.
        QualityTest active = await SeedActiveNumericTestAsync(code: "QT-CTRL-LISTI-A");
        QualityTest inactive = await SeedActiveNumericTestAsync(code: "QT-CTRL-LISTI-B");
        await SeedProductTestRequirementAsync(productId: DefaultProductId, qualityTestId: active.Id);
        await SeedProductTestRequirementAsync(productId: DefaultProductId, qualityTestId: inactive.Id, isActive: false);
        HttpClient client = CreateAuthenticatedClient("quality-tests:read");

        // Act
        HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/products/{DefaultProductId}/quality-tests?includeInactive=true");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            ProductQualityTestRequirementDto[]? items = await response.Content.ReadFromJsonAsync<ProductQualityTestRequirementDto[]>();
            items.Should().NotBeNull();
            items!.Length.Should().Be(2);
        }
    }

    [Test]
    public async Task ProductQualityTestsController_ListAsync_RequiredOnFilter_AppliedCorrectly()
    {
        // Arrange — Covers CHG-FEAT-010 B20 (GoodsReceipt filter returns GoodsReceipt + Both rows).
        QualityTest gr = await SeedActiveNumericTestAsync(code: "QT-CTRL-FLT-GR");
        QualityTest po = await SeedActiveNumericTestAsync(code: "QT-CTRL-FLT-PO");
        QualityTest both = await SeedActiveNumericTestAsync(code: "QT-CTRL-FLT-B");
        await SeedProductTestRequirementAsync(productId: DefaultProductId, qualityTestId: gr.Id, requiredOn: QualityTestRequirementScope.GoodsReceipt);
        await SeedProductTestRequirementAsync(productId: DefaultProductId, qualityTestId: po.Id, requiredOn: QualityTestRequirementScope.ProductionOutput);
        await SeedProductTestRequirementAsync(productId: DefaultProductId, qualityTestId: both.Id, requiredOn: QualityTestRequirementScope.Both);
        HttpClient client = CreateAuthenticatedClient("quality-tests:read");

        // Act
        HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/products/{DefaultProductId}/quality-tests?requiredOn=GoodsReceipt");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            ProductQualityTestRequirementDto[]? items = await response.Content.ReadFromJsonAsync<ProductQualityTestRequirementDto[]>();
            items.Should().NotBeNull();
            items!.Length.Should().Be(2);
            items.Select(i => i.QualityTestId).Should().BeEquivalentTo(new[] { gr.Id, both.Id });
        }
    }

    [Test]
    public async Task ProductQualityTestsController_ListAsync_UnknownProductId_Returns200WithEmpty()
    {
        // Arrange — Covers CHG-FEAT-010 B21 (no inventory lookup; 200 + []).
        HttpClient client = CreateAuthenticatedClient("quality-tests:read");

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/products/777777/quality-tests");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            ProductQualityTestRequirementDto[]? items = await response.Content.ReadFromJsonAsync<ProductQualityTestRequirementDto[]>();
            items.Should().NotBeNull();
            items!.Should().BeEmpty();
        }
    }

    [Test]
    public async Task ProductQualityTestsController_ListAsync_WithoutReadPermission_Returns403()
    {
        // Arrange — Covers CHG-FEAT-010 V12 / E7.
        HttpClient client = CreateAuthenticatedClient("quality-tests:update");

        // Act
        HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/products/{DefaultProductId}/quality-tests");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
