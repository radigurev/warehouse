using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Infrastructure.Services;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Evaluation;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.DBModel;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Services;

/// <summary>
/// Implements immutable test execution recording with auto-evaluation against acceptance criteria.
/// </summary>
public sealed class TestExecutionService : BaseEntityService<QualityDbContext>, ITestExecutionService
{
    private readonly IQualityEventService _eventService;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public TestExecutionService(
        QualityDbContext context,
        IMapper mapper,
        IQualityEventService eventService)
        : base(context, mapper)
    {
        _eventService = eventService;
    }

    /// <inheritdoc />
    public async Task<Result<TestExecutionDto>> RecordAsync(int orderId, int lineId, RecordTestExecutionRequest request, int userId, CancellationToken cancellationToken)
    {
        InspectionOrder? order = await Context.InspectionOrders.FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<TestExecutionDto>.Failure(QualityErrorCodes.InspectionOrderNotFound, "Inspection order not found.", 404);
        if (order.Status != InspectionOrderStatus.InProgress)
            return Result<TestExecutionDto>.Failure(QualityErrorCodes.InvalidInspectionStatusTransition, $"Cannot record an execution against an order in {order.Status} status.", 409);

        InspectionLine? line = await Context.InspectionLines.FirstOrDefaultAsync(l => l.Id == lineId && l.InspectionOrderId == orderId, cancellationToken).ConfigureAwait(false);
        if (line is null)
            return Result<TestExecutionDto>.Failure(QualityErrorCodes.InspectionLineNotFound, "Inspection line not found on this order.", 404);

        QualityTest? test = await Context.QualityTests.FirstOrDefaultAsync(t => t.Id == line.QualityTestId, cancellationToken).ConfigureAwait(false);
        if (test is null)
            return Result<TestExecutionDto>.Failure(QualityErrorCodes.QtNotFound, "Quality test not found.", 404);

        Result? kindCheck = ValidateValueForKind(line.MeasurementKind, request);
        if (kindCheck is not null)
            return Result<TestExecutionDto>.Failure(kindCheck.ErrorCode!, kindCheck.ErrorMessage!, kindCheck.StatusCode!.Value);

        (string outcome, Result? outcomeError) = DetermineOutcome(line.MeasurementKind, request, test.AcceptanceCriteriaJson);
        if (outcomeError is not null)
            return Result<TestExecutionDto>.Failure(outcomeError.ErrorCode!, outcomeError.ErrorMessage!, outcomeError.StatusCode!.Value);

        TestExecution execution = BuildExecution(orderId, lineId, line, request, outcome, userId);
        Context.TestExecutions.Add(execution);
        line.ExecutionStatus = InspectionLineExecutionStatus.InProgress;
        line.LineResult = outcome;
        line.ModifiedAtUtc = DateTime.UtcNow;
        line.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.TestExecuted, QualityEntityTypes.TestExecution,
            execution.Id, userId, payload: null, cancellationToken,
            inspectionOrderNumber: order.InspectionOrderNumber, qualityTestCode: line.QualityTestCode).ConfigureAwait(false);

        return MapToResult<TestExecution, TestExecutionDto>(execution);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<TestExecutionDto>>> ListForLineAsync(int orderId, int lineId, CancellationToken cancellationToken)
    {
        bool lineExists = await Context.InspectionLines
            .AnyAsync(l => l.Id == lineId && l.InspectionOrderId == orderId, cancellationToken)
            .ConfigureAwait(false);
        if (!lineExists)
            return Result<IReadOnlyList<TestExecutionDto>>.Failure(QualityErrorCodes.InspectionLineNotFound, "Inspection line not found on this order.", 404);

        List<TestExecution> executions = await Context.TestExecutions
            .AsNoTracking()
            .Where(e => e.InspectionLineId == lineId)
            .OrderBy(e => e.ExecutedAtUtc)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return MapListToResult<TestExecution, TestExecutionDto>(executions);
    }

    /// <summary>
    /// Validates that exactly one value field is supplied and matches the line's measurement kind.
    /// </summary>
    private static Result? ValidateValueForKind(string measurementKind, RecordTestExecutionRequest request)
    {
        int supplied = (request.NumericValue.HasValue ? 1 : 0)
            + (request.BooleanValue.HasValue ? 1 : 0)
            + (request.VisualPassed.HasValue ? 1 : 0);

        if (supplied != 1)
            return Result.Failure(QualityErrorCodes.ExecutionKindMismatch, "Exactly one of NumericValue, BooleanValue, or VisualPassed must be provided.", 400);

        return measurementKind switch
        {
            QualityMeasurementKind.Numeric when !request.NumericValue.HasValue
                => Result.Failure(QualityErrorCodes.ExecutionKindMismatch, "A numeric value is required for a Numeric test.", 400),
            QualityMeasurementKind.Boolean when !request.BooleanValue.HasValue
                => Result.Failure(QualityErrorCodes.ExecutionKindMismatch, "A boolean value is required for a Boolean test.", 400),
            QualityMeasurementKind.Visual when !request.VisualPassed.HasValue
                => Result.Failure(QualityErrorCodes.ExecutionKindMismatch, "A VisualPassed flag is required for a Visual test.", 400),
            _ => null
        };
    }

    /// <summary>
    /// Determines the outcome by auto-evaluating against acceptance criteria, honoring the
    /// caller's Inconclusive override only for Visual tests with non-empty notes.
    /// </summary>
    private static (string outcome, Result? error) DetermineOutcome(string measurementKind, RecordTestExecutionRequest request, string criteriaJson)
    {
        bool isInconclusiveOverride = string.Equals(request.Outcome, TestExecutionOutcome.Inconclusive, StringComparison.OrdinalIgnoreCase);
        if (isInconclusiveOverride && measurementKind != QualityMeasurementKind.Visual)
            return (string.Empty, Result.Failure(QualityErrorCodes.InconclusiveNotAllowedForKind, "Inconclusive outcome is only permitted for Visual tests.", 400));
        if (isInconclusiveOverride && string.IsNullOrWhiteSpace(request.Notes))
            return (string.Empty, Result.Failure(QualityErrorCodes.InconclusiveRequiresNotes, "Notes are required when recording an Inconclusive outcome.", 400));
        if (isInconclusiveOverride)
            return (TestExecutionOutcome.Inconclusive, null);

        string outcome = measurementKind switch
        {
            QualityMeasurementKind.Numeric => AcceptanceCriteriaEvaluator.EvaluateNumeric(request.NumericValue!.Value, criteriaJson),
            QualityMeasurementKind.Boolean => AcceptanceCriteriaEvaluator.EvaluateBoolean(request.BooleanValue!.Value, criteriaJson),
            QualityMeasurementKind.Visual => AcceptanceCriteriaEvaluator.EvaluateVisual(request.VisualPassed!.Value),
            _ => TestExecutionOutcome.Failed
        };
        return (outcome, null);
    }

    /// <summary>
    /// Builds an immutable TestExecution entity from the request and evaluated outcome.
    /// </summary>
    private static TestExecution BuildExecution(int orderId, int lineId, InspectionLine line, RecordTestExecutionRequest request, string outcome, int userId)
    {
        return new TestExecution
        {
            InspectionOrderId = orderId,
            InspectionLineId = lineId,
            QualityTestId = line.QualityTestId,
            MeasurementKindSnapshot = line.MeasurementKind,
            NumericValue = request.NumericValue,
            BooleanValue = request.BooleanValue,
            VisualPassed = request.VisualPassed,
            Outcome = outcome,
            Notes = request.Notes,
            ExecutedAtUtc = DateTime.UtcNow,
            ExecutedByUserId = userId
        };
    }
}
