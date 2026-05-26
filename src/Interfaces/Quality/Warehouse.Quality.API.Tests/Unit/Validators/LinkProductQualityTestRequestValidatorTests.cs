using FluentAssertions;
using FluentValidation.Results;
using Warehouse.Common.ErrorCodes;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Validators;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Tests.Unit.Validators;

/// <summary>
/// Validator tests for <see cref="LinkProductQualityTestRequestValidator"/>. Covers CHG-FEAT-010 §3 V2/V3.
/// </summary>
[TestFixture]
[Category("CHG-FEAT-010")]
public sealed class LinkProductQualityTestRequestValidatorTests
{
    private LinkProductQualityTestRequestValidator _sut = null!;

    [SetUp]
    public void SetUp() => _sut = new LinkProductQualityTestRequestValidator();

    private static LinkProductQualityTestRequest Build(int qualityTestId = 5, string requiredOn = QualityTestRequirementScope.Both) => new()
    {
        QualityTestId = qualityTestId,
        RequiredOn = requiredOn
    };

    [Test]
    public void LinkProductQualityTestRequestValidator_QualityTestIdZero_ReportsInvalid()
    {
        // Arrange — Covers CHG-FEAT-010 V2.
        LinkProductQualityTestRequest request = Build(qualityTestId: 0);

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.QtNotFound);
        }
    }

    [Test]
    public void LinkProductQualityTestRequestValidator_RequiredOnNullOrEmpty_ReportsInvalidScope()
    {
        // Arrange — Covers CHG-FEAT-010 V3 (empty RequiredOn rejected).
        LinkProductQualityTestRequest request = Build(requiredOn: string.Empty);

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidQtRequirementScope);
        }
    }

    [Test]
    public void LinkProductQualityTestRequestValidator_RequiredOnUnknownValue_ReportsInvalidScope()
    {
        // Arrange — Covers CHG-FEAT-010 V3 / E5 (Manual intentionally not a valid scope — Q1).
        LinkProductQualityTestRequest request = Build(requiredOn: "Manual");

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.ErrorCode == QualityErrorCodes.InvalidQtRequirementScope);
        }
    }

    [TestCase(QualityTestRequirementScope.GoodsReceipt)]
    [TestCase(QualityTestRequirementScope.ProductionOutput)]
    [TestCase(QualityTestRequirementScope.Both)]
    public void LinkProductQualityTestRequestValidator_ValidScopeValue_Accepted(string requiredOn)
    {
        // Arrange — Covers CHG-FEAT-010 V3 (every valid scope value passes).
        LinkProductQualityTestRequest request = Build(requiredOn: requiredOn);

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }
}
