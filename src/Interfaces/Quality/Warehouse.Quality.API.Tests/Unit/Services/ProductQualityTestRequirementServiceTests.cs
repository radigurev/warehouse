using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.API.Services;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for <see cref="ProductQualityTestRequirementService"/>. Covers CHG-FEAT-010 §2.1, §2.2, §2.3.
/// </summary>
[TestFixture]
[Category("CHG-FEAT-010")]
public sealed class ProductQualityTestRequirementServiceTests : QualityTestBase
{
    private Mock<IInventoryClient> _mockInventoryClient = null!;
    private Mock<IQualityEventService> _mockEventService = null!;
    private ProductQualityTestRequirementService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockInventoryClient = new Mock<IInventoryClient>(MockBehavior.Strict);
        _mockEventService = new Mock<IQualityEventService>(MockBehavior.Loose);

        _sut = new ProductQualityTestRequirementService(
            Context,
            Mapper,
            _mockInventoryClient.Object,
            _mockEventService.Object);
    }

    private void ConfigureProductLookupSuccess(int productId)
    {
        _mockInventoryClient
            .Setup(c => c.GetProductByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Success(new ProductDetailDto
            {
                Id = productId,
                Code = $"P-{productId}",
                Name = "Product",
                UnitOfMeasureId = 1,
                UnitOfMeasureName = "EA",
                RequiresBatchTracking = false,
                RequiresInspection = true,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            }));
    }

    private void ConfigureProductLookupFailure(int productId, string errorCode, int statusCode)
    {
        _mockInventoryClient
            .Setup(c => c.GetProductByIdAsync(productId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Failure(errorCode, "Inventory failure stub.", statusCode));
    }

    [Test]
    public async Task ProductQualityTestRequirementService_LinkAsync_ValidProductAndActiveTest_PersistsRow()
    {
        // Arrange — Covers CHG-FEAT-010 §2.1 / B5.
        ConfigureProductLookupSuccess(productId: 101);
        QualityTest test = await SeedQualityTestAsync(code: "QT-LINK-1");
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = test.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        Result<ProductQualityTestRequirementDto> result =
            await _sut.LinkAsync(productId: 101, request, userId: 7, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.StatusCode.Should().Be(201);
            result.Value!.ProductId.Should().Be(101);
            result.Value.QualityTestId.Should().Be(test.Id);
            result.Value.IsActive.Should().BeTrue();
            result.Value.CreatedAtUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
        }
        int rowCount = await Context.ProductQualityTestRequirements.CountAsync();
        rowCount.Should().Be(1);
    }

    [Test]
    public async Task ProductQualityTestRequirementService_LinkAsync_ProductNotFound_ReturnsInvalidInputProduct()
    {
        // Arrange — Covers CHG-FEAT-010 B3 / V4 / E1.
        ConfigureProductLookupFailure(productId: 999, errorCode: "PRODUCT_NOT_FOUND", statusCode: 404);
        QualityTest test = await SeedQualityTestAsync(code: "QT-NOPROD-1");
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = test.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        Result<ProductQualityTestRequirementDto> result =
            await _sut.LinkAsync(productId: 999, request, userId: 7, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.InvalidInputProduct);
            result.StatusCode.Should().Be(400);
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_LinkAsync_InventoryServiceUnavailable_ReturnsServiceUnavailable()
    {
        // Arrange — Covers CHG-FEAT-010 E9.
        ConfigureProductLookupFailure(productId: 101, errorCode: CommonErrorCodes.ServiceUnavailable, statusCode: 503);
        QualityTest test = await SeedQualityTestAsync(code: "QT-503-1");
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = test.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        Result<ProductQualityTestRequirementDto> result =
            await _sut.LinkAsync(productId: 101, request, userId: 7, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(CommonErrorCodes.ServiceUnavailable);
            result.StatusCode.Should().Be(503);
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_LinkAsync_QualityTestNotFound_ReturnsQtNotFound()
    {
        // Arrange — Covers CHG-FEAT-010 B4 / V5 / E2.
        ConfigureProductLookupSuccess(productId: 101);
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = 9999,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        Result<ProductQualityTestRequirementDto> result =
            await _sut.LinkAsync(productId: 101, request, userId: 7, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.QtNotFound);
            result.StatusCode.Should().Be(404);
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_LinkAsync_DraftQualityTest_ReturnsQtNotActiveForRequirement()
    {
        // Arrange — Covers CHG-FEAT-010 B29 / V5 / E3.
        ConfigureProductLookupSuccess(productId: 101);
        QualityTest draft = await SeedQualityTestAsync(code: "QT-DRAFT-1", status: QualityTestStatus.Draft);
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = draft.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        Result<ProductQualityTestRequirementDto> result =
            await _sut.LinkAsync(productId: 101, request, userId: 7, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.QtNotActiveForRequirement);
            result.StatusCode.Should().Be(409);
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_LinkAsync_RetiredQualityTest_ReturnsQtNotActiveForRequirement()
    {
        // Arrange — Covers CHG-FEAT-010 B30.
        ConfigureProductLookupSuccess(productId: 101);
        QualityTest retired = await SeedQualityTestAsync(code: "QT-RET-1", status: QualityTestStatus.Retired);
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = retired.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        Result<ProductQualityTestRequirementDto> result =
            await _sut.LinkAsync(productId: 101, request, userId: 7, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.QtNotActiveForRequirement);
            result.StatusCode.Should().Be(409);
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_LinkAsync_DuplicateActivePair_ReturnsDuplicate()
    {
        // Arrange — Covers CHG-FEAT-010 B6 / V6 / E4.
        ConfigureProductLookupSuccess(productId: 101);
        QualityTest test = await SeedQualityTestAsync(code: "QT-DUP-1");
        await SeedProductTestRequirementAsync(productId: 101, qualityTestId: test.Id);
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = test.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        Result<ProductQualityTestRequirementDto> result =
            await _sut.LinkAsync(productId: 101, request, userId: 7, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.DuplicateProductTestRequirement);
            result.StatusCode.Should().Be(409);
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_LinkAsync_ReactivatesSoftDeletedRow()
    {
        // Arrange — Covers CHG-FEAT-010 B7 / B34.
        ConfigureProductLookupSuccess(productId: 101);
        QualityTest test = await SeedQualityTestAsync(code: "QT-REACT-1");
        ProductQualityTestRequirement existing = await SeedProductTestRequirementAsync(
            productId: 101, qualityTestId: test.Id, requiredOn: QualityTestRequirementScope.GoodsReceipt, isActive: false);
        existing.DeactivatedAtUtc = DateTime.UtcNow.AddHours(-1);
        existing.DeactivatedByUserId = 99;
        await Context.SaveChangesAsync(CancellationToken.None);

        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = test.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        Result<ProductQualityTestRequirementDto> result =
            await _sut.LinkAsync(productId: 101, request, userId: 7, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.StatusCode.Should().Be(200);
            result.Value!.IsActive.Should().BeTrue();
            result.Value.RequiredOn.Should().Be(QualityTestRequirementScope.Both);
            result.Value.DeactivatedAtUtc.Should().BeNull();
        }
        int rowCount = await Context.ProductQualityTestRequirements.CountAsync();
        rowCount.Should().Be(1);
    }

    [Test]
    public async Task ProductQualityTestRequirementService_LinkAsync_PublishesQualityEvent()
    {
        // Arrange — Covers CHG-FEAT-010 B8.
        ConfigureProductLookupSuccess(productId: 101);
        QualityTest test = await SeedQualityTestAsync(code: "QT-EVT-1");
        LinkProductQualityTestRequest request = new()
        {
            QualityTestId = test.Id,
            RequiredOn = QualityTestRequirementScope.Both
        };

        // Act
        Result<ProductQualityTestRequirementDto> result =
            await _sut.LinkAsync(productId: 101, request, userId: 7, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _mockEventService.Verify(
            e => e.RecordEventAsync(
                QualityEventTypes.RequirementLinked,
                QualityEntityTypes.ProductQualityTestRequirement,
                It.IsAny<int>(),
                7,
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<string?>(),
                It.IsAny<string?>()),
            Times.Once);
    }

    [Test]
    public async Task ProductQualityTestRequirementService_UnlinkAsync_ActiveRow_SoftDeletes()
    {
        // Arrange — Covers CHG-FEAT-010 B12.
        QualityTest test = await SeedQualityTestAsync(code: "QT-UNLINK-1");
        await SeedProductTestRequirementAsync(productId: 101, qualityTestId: test.Id);

        // Act
        Result result = await _sut.UnlinkAsync(productId: 101, qualityTestId: test.Id, userId: 7, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        ProductQualityTestRequirement row = await Context.ProductQualityTestRequirements.SingleAsync();
        using (new FluentAssertions.Execution.AssertionScope())
        {
            row.IsActive.Should().BeFalse();
            row.DeactivatedAtUtc.Should().NotBeNull();
            row.DeactivatedByUserId.Should().Be(7);
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_UnlinkAsync_NoMatchingRow_ReturnsNotFound()
    {
        // Arrange — Covers CHG-FEAT-010 B11 / E6.
        QualityTest test = await SeedQualityTestAsync(code: "QT-UN-404-1");

        // Act
        Result result = await _sut.UnlinkAsync(productId: 101, qualityTestId: test.Id, userId: 7, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.ProductTestRequirementNotFound);
            result.StatusCode.Should().Be(404);
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_UnlinkAsync_AlreadyInactive_ReturnsNotFound()
    {
        // Arrange — Covers CHG-FEAT-010 B11 / B35.
        QualityTest test = await SeedQualityTestAsync(code: "QT-UN-INACT-1");
        await SeedProductTestRequirementAsync(productId: 101, qualityTestId: test.Id, isActive: false);

        // Act
        Result result = await _sut.UnlinkAsync(productId: 101, qualityTestId: test.Id, userId: 7, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.ProductTestRequirementNotFound);
            result.StatusCode.Should().Be(404);
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_UnlinkAsync_PublishesQualityEvent()
    {
        // Arrange — Covers CHG-FEAT-010 B13.
        QualityTest test = await SeedQualityTestAsync(code: "QT-UN-EVT-1");
        await SeedProductTestRequirementAsync(productId: 101, qualityTestId: test.Id);

        // Act
        Result result = await _sut.UnlinkAsync(productId: 101, qualityTestId: test.Id, userId: 7, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _mockEventService.Verify(
            e => e.RecordEventAsync(
                QualityEventTypes.RequirementUnlinked,
                QualityEntityTypes.ProductQualityTestRequirement,
                It.IsAny<int>(),
                7,
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<string?>(),
                It.IsAny<string?>()),
            Times.Once);
    }

    [Test]
    public async Task ProductQualityTestRequirementService_ListAsync_NoRows_ReturnsEmpty()
    {
        // Arrange — Covers CHG-FEAT-010 B17 / B21.

        // Act
        Result<IReadOnlyList<ProductQualityTestRequirementDto>> result =
            await _sut.ListAsync(productId: 555, includeInactive: false, requiredOn: null, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value.Should().NotBeNull();
            result.Value!.Should().BeEmpty();
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_ListAsync_DefaultExcludesInactive()
    {
        // Arrange — Covers CHG-FEAT-010 B19.
        QualityTest active = await SeedQualityTestAsync(code: "QT-LIST-A");
        QualityTest inactive = await SeedQualityTestAsync(code: "QT-LIST-B");
        await SeedProductTestRequirementAsync(productId: 101, qualityTestId: active.Id);
        await SeedProductTestRequirementAsync(productId: 101, qualityTestId: inactive.Id, isActive: false);

        // Act
        Result<IReadOnlyList<ProductQualityTestRequirementDto>> result =
            await _sut.ListAsync(productId: 101, includeInactive: false, requiredOn: null, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Should().HaveCount(1);
            result.Value!.Single().QualityTestId.Should().Be(active.Id);
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_ListAsync_IncludeInactiveTrue_IncludesAll()
    {
        // Arrange — Covers CHG-FEAT-010 B19.
        QualityTest active = await SeedQualityTestAsync(code: "QT-LIST-INC-A");
        QualityTest inactive = await SeedQualityTestAsync(code: "QT-LIST-INC-B");
        await SeedProductTestRequirementAsync(productId: 101, qualityTestId: active.Id);
        await SeedProductTestRequirementAsync(productId: 101, qualityTestId: inactive.Id, isActive: false);

        // Act
        Result<IReadOnlyList<ProductQualityTestRequirementDto>> result =
            await _sut.ListAsync(productId: 101, includeInactive: true, requiredOn: null, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Should().HaveCount(2);
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_ListAsync_RequiredOnFilterMatchesBoth()
    {
        // Arrange — Covers CHG-FEAT-010 B20 (Both matches every specific scope).
        QualityTest both = await SeedQualityTestAsync(code: "QT-LIST-BOTH-1");
        await SeedProductTestRequirementAsync(productId: 101, qualityTestId: both.Id, requiredOn: QualityTestRequirementScope.Both);

        // Act
        Result<IReadOnlyList<ProductQualityTestRequirementDto>> result = await _sut.ListAsync(
            productId: 101,
            includeInactive: false,
            requiredOn: QualityTestRequirementScope.GoodsReceipt,
            CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Should().HaveCount(1);
            result.Value!.Single().RequiredOn.Should().Be(QualityTestRequirementScope.Both);
        }
    }

    [Test]
    public async Task ProductQualityTestRequirementService_ListAsync_RequiredOnFilterExcludesNonMatching()
    {
        // Arrange — Covers CHG-FEAT-010 B20 (non-matching scope excluded).
        QualityTest gr = await SeedQualityTestAsync(code: "QT-LIST-EX-1");
        await SeedProductTestRequirementAsync(productId: 101, qualityTestId: gr.Id, requiredOn: QualityTestRequirementScope.GoodsReceipt);

        // Act
        Result<IReadOnlyList<ProductQualityTestRequirementDto>> result = await _sut.ListAsync(
            productId: 101,
            includeInactive: false,
            requiredOn: QualityTestRequirementScope.ProductionOutput,
            CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Should().BeEmpty();
        }
    }
}
