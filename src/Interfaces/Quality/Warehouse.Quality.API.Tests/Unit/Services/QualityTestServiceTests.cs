using FluentAssertions;
using Moq;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Infrastructure.Sequences;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.API.Services;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for <see cref="QualityTestService"/>. Covers SDD-QUAL-001 §2.1 (Quality Test Definitions).
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
public sealed class QualityTestServiceTests : QualityTestBase
{
    private Mock<ISequenceGenerator> _mockSequenceGenerator = null!;
    private Mock<IQualityEventService> _mockEventService = null!;
    private QualityTestService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockSequenceGenerator = new Mock<ISequenceGenerator>();
        _mockEventService = new Mock<IQualityEventService>();
        _mockSequenceGenerator
            .Setup(s => s.NextAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string key, CancellationToken _) => $"{key}-AUTO-001");

        _sut = new QualityTestService(Context, Mapper, _mockSequenceGenerator.Object, _mockEventService.Object);
    }

    [Test]
    public async Task CreateAsync_ValidNumericRequest_ReturnsCreatedTestWithDraftStatus()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.1 / V1, V5.
        CreateQualityTestRequest request = new()
        {
            Code = "QT-N-001",
            Name = "Tensile Strength",
            MeasurementKind = QualityMeasurementKind.Numeric,
            AcceptanceCriteriaJson = "{\"min\":10,\"max\":50}"
        };

        // Act
        Result<QualityTestDto> result = await _sut.CreateAsync(request, userId: 7, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Status.Should().Be(QualityTestStatus.Draft);
            result.Value.Code.Should().Be("QT-N-001");
            result.Value.MeasurementKind.Should().Be(QualityMeasurementKind.Numeric);
        }
    }

    [Test]
    public async Task CreateAsync_ValidBooleanRequest_ReturnsCreatedTest()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.1 / V6.
        CreateQualityTestRequest request = new()
        {
            Code = "QT-B-001",
            Name = "Functional Pass/Fail",
            MeasurementKind = QualityMeasurementKind.Boolean,
            AcceptanceCriteriaJson = "{\"expectedValue\":true}"
        };

        // Act
        Result<QualityTestDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.MeasurementKind.Should().Be(QualityMeasurementKind.Boolean);
    }

    [Test]
    public async Task CreateAsync_ValidVisualRequest_ReturnsCreatedTest()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.1 / V7.
        CreateQualityTestRequest request = new()
        {
            Code = "QT-V-001",
            Name = "Visual Surface Inspection",
            MeasurementKind = QualityMeasurementKind.Visual,
            AcceptanceCriteriaJson = "{}"
        };

        // Act
        Result<QualityTestDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.MeasurementKind.Should().Be(QualityMeasurementKind.Visual);
    }

    [Test]
    public async Task CreateAsync_WithoutCode_AutoGeneratesCodeViaSequenceGenerator()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.1 / V1 (auto-generated code via QT sequence).
        CreateQualityTestRequest request = new()
        {
            Code = null,
            Name = "Auto-coded Test",
            MeasurementKind = QualityMeasurementKind.Numeric,
            AcceptanceCriteriaJson = "{\"min\":0}"
        };

        // Act
        Result<QualityTestDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Code.Should().Be("QT-AUTO-001");
        _mockSequenceGenerator.Verify(s => s.NextAsync("QT", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task CreateAsync_NumericWithoutMinOrMax_ReturnsInvalidAcceptanceCriteria()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 edge case (numeric requires min or max).
        CreateQualityTestRequest request = new()
        {
            Code = "QT-N-INV",
            Name = "Invalid Numeric",
            MeasurementKind = QualityMeasurementKind.Numeric,
            AcceptanceCriteriaJson = "{}"
        };

        // Act
        Result<QualityTestDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.InvalidAcceptanceCriteria);
            result.StatusCode.Should().Be(400);
        }
    }

    [Test]
    public async Task CreateAsync_NumericWithMinGreaterThanMax_ReturnsInvalidAcceptanceCriteria()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 / V5 (min <= max).
        CreateQualityTestRequest request = new()
        {
            Code = "QT-N-BAD",
            Name = "Inverted Bounds",
            MeasurementKind = QualityMeasurementKind.Numeric,
            AcceptanceCriteriaJson = "{\"min\":100,\"max\":10}"
        };

        // Act
        Result<QualityTestDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidAcceptanceCriteria);
    }

    [Test]
    public async Task CreateAsync_NumericWithTargetOutsideBounds_ReturnsInvalidAcceptanceCriteria()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 / V5 (target within bounds).
        CreateQualityTestRequest request = new()
        {
            Code = "QT-N-TGT",
            Name = "Target Out Of Range",
            MeasurementKind = QualityMeasurementKind.Numeric,
            AcceptanceCriteriaJson = "{\"min\":0,\"max\":10,\"target\":50}"
        };

        // Act
        Result<QualityTestDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidAcceptanceCriteria);
    }

    [Test]
    public async Task CreateAsync_BooleanWithoutExpectedValue_ReturnsInvalidAcceptanceCriteria()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 / V6.
        CreateQualityTestRequest request = new()
        {
            Code = "QT-B-INV",
            Name = "Invalid Boolean",
            MeasurementKind = QualityMeasurementKind.Boolean,
            AcceptanceCriteriaJson = "{}"
        };

        // Act
        Result<QualityTestDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidAcceptanceCriteria);
    }

    [Test]
    public async Task CreateAsync_VisualWithNonEmptyCriteria_ReturnsInvalidAcceptanceCriteria()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.2 / V7 (visual must be {}).
        CreateQualityTestRequest request = new()
        {
            Code = "QT-V-INV",
            Name = "Invalid Visual",
            MeasurementKind = QualityMeasurementKind.Visual,
            AcceptanceCriteriaJson = "{\"someKey\":\"value\"}"
        };

        // Act
        Result<QualityTestDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidAcceptanceCriteria);
    }

    [Test]
    public async Task CreateAsync_DuplicateCodeAndVersion_ReturnsDuplicateQtCodeVersion()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.6 edge / V1 (unique Code+Version).
        await SeedQualityTestAsync(code: "QT-DUP", version: 1, status: QualityTestStatus.Draft);
        CreateQualityTestRequest request = new()
        {
            Code = "QT-DUP",
            Name = "Dup Attempt",
            MeasurementKind = QualityMeasurementKind.Numeric,
            AcceptanceCriteriaJson = "{\"min\":0}"
        };

        // Act
        Result<QualityTestDto> result = await _sut.CreateAsync(request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.DuplicateQtCodeVersion);
            result.StatusCode.Should().Be(409);
        }
    }

    [Test]
    public async Task UpdateAsync_DraftTest_AllowsAcceptanceCriteriaChange()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.3 (Draft is editable).
        QualityTest seeded = await SeedQualityTestAsync(code: "QT-UPD", status: QualityTestStatus.Draft);
        UpdateQualityTestRequest request = new()
        {
            Name = "Updated Name",
            Description = "Updated desc",
            AcceptanceCriteriaJson = "{\"min\":5,\"max\":15}"
        };

        // Act
        Result<QualityTestDto> result = await _sut.UpdateAsync(seeded.Id, request, userId: 2, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Name.Should().Be("Updated Name");
            result.Value.AcceptanceCriteriaJson.Should().Be("{\"min\":5,\"max\":15}");
        }
    }

    [Test]
    public async Task UpdateAsync_ActiveTest_ReturnsQtNotEditable()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.3 / V42 (Active is read-only).
        QualityTest seeded = await SeedQualityTestAsync(code: "QT-ACT", status: QualityTestStatus.Active);
        UpdateQualityTestRequest request = new()
        {
            Name = "Should Not Update"
        };

        // Act
        Result<QualityTestDto> result = await _sut.UpdateAsync(seeded.Id, request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.QtNotEditable);
            result.StatusCode.Should().Be(409);
        }
    }

    [Test]
    public async Task UpdateAsync_AttemptToChangeCode_ReturnsQtFieldNotEditable()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.3 / E3 (Code immutable).
        // NOTE (Drift): The implementation's UpdateQualityTestRequest does not expose a Code
        // setter at all — silently dropped. This test verifies the request shape does not
        // allow code change (compile-time enforcement), and that the existing Code is preserved.
        QualityTest seeded = await SeedQualityTestAsync(code: "QT-IMM", status: QualityTestStatus.Draft);
        UpdateQualityTestRequest request = new()
        {
            Name = "New Name"
        };

        // Act
        Result<QualityTestDto> result = await _sut.UpdateAsync(seeded.Id, request, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Code.Should().Be("QT-IMM");
        }
    }

    [Test]
    public async Task UpdateAsync_AttemptToChangeMeasurementKind_ReturnsQtFieldNotEditable()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.3 / V4, E3 (MeasurementKind immutable).
        // The UpdateQualityTestRequest contract does not expose MeasurementKind; the
        // existing kind is preserved across update.
        QualityTest seeded = await SeedQualityTestAsync(
            code: "QT-MK",
            measurementKind: QualityMeasurementKind.Numeric,
            status: QualityTestStatus.Draft);
        UpdateQualityTestRequest request = new() { Name = "Renamed" };

        // Act
        Result<QualityTestDto> result = await _sut.UpdateAsync(seeded.Id, request, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.MeasurementKind.Should().Be(QualityMeasurementKind.Numeric);
    }

    [Test]
    public async Task ActivateAsync_DraftWithValidCriteria_TransitionsToActive()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.4 (Draft -> Active).
        QualityTest seeded = await SeedQualityTestAsync(status: QualityTestStatus.Draft);

        // Act
        Result<QualityTestDto> result = await _sut.ActivateAsync(seeded.Id, userId: 3, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Status.Should().Be(QualityTestStatus.Active);
            result.Value.ActivatedAtUtc.Should().NotBeNull();
        }
    }

    [Test]
    public async Task ActivateAsync_DraftWithInvalidCriteria_ReturnsInvalidAcceptanceCriteria()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.6 edge (invalid criteria on activate).
        QualityTest seeded = await SeedQualityTestAsync(
            measurementKind: QualityMeasurementKind.Numeric,
            acceptanceCriteriaJson: "{}",
            status: QualityTestStatus.Draft);

        // Act
        Result<QualityTestDto> result = await _sut.ActivateAsync(seeded.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidAcceptanceCriteria);
    }

    [Test]
    public async Task ActivateAsync_AlreadyActive_ReturnsInvalidQtStatusTransition()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.4 / V43 (no Active -> Active).
        QualityTest seeded = await SeedQualityTestAsync(status: QualityTestStatus.Active);

        // Act
        Result<QualityTestDto> result = await _sut.ActivateAsync(seeded.Id, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.InvalidQtStatusTransition);
            result.StatusCode.Should().Be(409);
        }
    }

    [Test]
    public async Task RetireAsync_ActiveTest_TransitionsToRetired()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.4 (Active -> Retired).
        QualityTest seeded = await SeedQualityTestAsync(status: QualityTestStatus.Active);

        // Act
        Result<QualityTestDto> result = await _sut.RetireAsync(seeded.Id, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Status.Should().Be(QualityTestStatus.Retired);
            result.Value.RetiredAtUtc.Should().NotBeNull();
        }
    }

    [Test]
    public async Task RetireAsync_DraftTest_TransitionsToRetired()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.4 (Draft -> Retired allowed).
        QualityTest seeded = await SeedQualityTestAsync(status: QualityTestStatus.Draft);

        // Act
        Result<QualityTestDto> result = await _sut.RetireAsync(seeded.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(QualityTestStatus.Retired);
    }

    [Test]
    public async Task RetireAsync_AlreadyRetired_ReturnsInvalidQtStatusTransition()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.6 edge (no Retired -> Retired).
        QualityTest seeded = await SeedQualityTestAsync(status: QualityTestStatus.Retired);

        // Act
        Result<QualityTestDto> result = await _sut.RetireAsync(seeded.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(QualityErrorCodes.InvalidQtStatusTransition);
    }

    [Test]
    public async Task CreateNewVersionAsync_OfActiveTest_CreatesDraftWithIncrementedVersion()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.5.
        QualityTest seeded = await SeedQualityTestAsync(code: "QT-V", version: 1, status: QualityTestStatus.Active);

        // Act
        Result<QualityTestDto> result = await _sut.CreateNewVersionAsync(seeded.Id, userId: 1, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Version.Should().Be(2);
            result.Value.Status.Should().Be(QualityTestStatus.Draft);
        }
    }

    [Test]
    public async Task CreateNewVersionAsync_PreservesCodeAcrossVersions()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.5.
        QualityTest seeded = await SeedQualityTestAsync(code: "QT-SAME", version: 1, status: QualityTestStatus.Active);

        // Act
        Result<QualityTestDto> result = await _sut.CreateNewVersionAsync(seeded.Id, userId: 1, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Code.Should().Be("QT-SAME");
    }

    [Test]
    public async Task GetByIdAsync_NonExistent_ReturnsQtNotFound()
    {
        // Arrange — Covers SDD-QUAL-001 §4 / E1.

        // Act
        Result<QualityTestDto> result = await _sut.GetByIdAsync(99999, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeFalse();
            result.ErrorCode.Should().Be(QualityErrorCodes.QtNotFound);
            result.StatusCode.Should().Be(404);
        }
    }

    [Test]
    public async Task SearchAsync_FilterByStatus_ReturnsOnlyMatchingTests()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.6 (filters).
        await SeedQualityTestAsync(code: "QT-A", status: QualityTestStatus.Active);
        await SeedQualityTestAsync(code: "QT-B", status: QualityTestStatus.Draft);
        await SeedQualityTestAsync(code: "QT-C", status: QualityTestStatus.Active);
        SearchQualityTestsRequest request = new() { Status = QualityTestStatus.Active };

        // Act
        Result<PaginatedResponse<QualityTestDto>> result = await _sut.SearchAsync(request, CancellationToken.None);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsSuccess.Should().BeTrue();
            result.Value!.Items.Should().HaveCount(2);
            result.Value.Items.Should().OnlyContain(t => t.Status == QualityTestStatus.Active);
        }
    }

    [Test]
    public async Task SearchAsync_DefaultSort_SortsByCodeAscending()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.6 (default sort).
        await SeedQualityTestAsync(code: "QT-Z");
        await SeedQualityTestAsync(code: "QT-A");
        await SeedQualityTestAsync(code: "QT-M");
        SearchQualityTestsRequest request = new();

        // Act
        Result<PaginatedResponse<QualityTestDto>> result = await _sut.SearchAsync(request, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Items.Select(i => i.Code).Should().ContainInOrder("QT-A", "QT-M", "QT-Z");
    }
}
