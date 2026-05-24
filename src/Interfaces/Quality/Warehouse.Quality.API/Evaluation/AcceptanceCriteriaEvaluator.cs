using System.Text.Json;
using Warehouse.Quality.API.Constants;

namespace Warehouse.Quality.API.Evaluation;

/// <summary>
/// Static helper for validating and evaluating quality-test acceptance criteria per
/// SDD-QUAL-001 §2.1.2 / §2.3.2.
/// </summary>
public static class AcceptanceCriteriaEvaluator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Validates the shape of an acceptance-criteria JSON payload for the given measurement kind.
    /// </summary>
    public static bool TryValidateCriteria(string measurementKind, string json, out string? error)
    {
        error = null;
        try
        {
            JsonDocument doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            JsonElement root = doc.RootElement;

            return measurementKind switch
            {
                QualityMeasurementKind.Numeric => ValidateNumeric(root, out error),
                QualityMeasurementKind.Boolean => ValidateBoolean(root, out error),
                QualityMeasurementKind.Visual => ValidateVisual(root, out error),
                _ => SetError("Unknown measurement kind.", out error)
            };
        }
        catch (JsonException ex)
        {
            error = "Acceptance criteria must be valid JSON: " + ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Evaluates a recorded numeric value against the acceptance-criteria payload.
    /// </summary>
    public static string EvaluateNumeric(decimal value, string criteriaJson)
    {
        NumericCriteria criteria = ParseNumeric(criteriaJson);

        if (criteria.Min.HasValue && value < criteria.Min.Value)
            return TestExecutionOutcome.Failed;

        if (criteria.Max.HasValue && value > criteria.Max.Value)
            return TestExecutionOutcome.Failed;

        return TestExecutionOutcome.Passed;
    }

    /// <summary>
    /// Evaluates a recorded boolean value against the acceptance-criteria payload.
    /// </summary>
    public static string EvaluateBoolean(bool value, string criteriaJson)
    {
        BooleanCriteria criteria = ParseBoolean(criteriaJson);
        return value == criteria.ExpectedValue
            ? TestExecutionOutcome.Passed
            : TestExecutionOutcome.Failed;
    }

    /// <summary>
    /// Evaluates a recorded visual pass/fail flag.
    /// </summary>
    public static string EvaluateVisual(bool passed) =>
        passed ? TestExecutionOutcome.Passed : TestExecutionOutcome.Failed;

    /// <summary>
    /// Returns a normalized empty payload for the supplied measurement kind (used when spawning a
    /// new version of a test that requires criteria re-entry).
    /// </summary>
    public static string EmptyPayloadForKind(string measurementKind) => "{}";

    private static bool ValidateNumeric(JsonElement root, out string? error)
    {
        error = null;
        bool hasMin = root.TryGetProperty("min", out JsonElement minEl) && minEl.ValueKind == JsonValueKind.Number;
        bool hasMax = root.TryGetProperty("max", out JsonElement maxEl) && maxEl.ValueKind == JsonValueKind.Number;

        if (!hasMin && !hasMax)
        {
            error = "Numeric criteria require at least one of 'min' or 'max'.";
            return false;
        }

        decimal? min = hasMin ? minEl.GetDecimal() : null;
        decimal? max = hasMax ? maxEl.GetDecimal() : null;

        if (min.HasValue && max.HasValue && min.Value > max.Value)
        {
            error = "Numeric criteria require min <= max.";
            return false;
        }

        if (root.TryGetProperty("target", out JsonElement targetEl) && targetEl.ValueKind == JsonValueKind.Number)
        {
            decimal target = targetEl.GetDecimal();
            if ((min.HasValue && target < min.Value) || (max.HasValue && target > max.Value))
            {
                error = "Numeric target must satisfy min <= target <= max.";
                return false;
            }
        }

        if (root.TryGetProperty("decimalPlaces", out JsonElement dpEl) && dpEl.ValueKind == JsonValueKind.Number)
        {
            int dp = dpEl.GetInt32();
            if (dp < 0 || dp > 6)
            {
                error = "Numeric decimalPlaces must be between 0 and 6.";
                return false;
            }
        }

        return true;
    }

    private static bool ValidateBoolean(JsonElement root, out string? error)
    {
        error = null;
        if (!root.TryGetProperty("expectedValue", out JsonElement expectedEl)
            || (expectedEl.ValueKind != JsonValueKind.True && expectedEl.ValueKind != JsonValueKind.False))
        {
            error = "Boolean criteria require an 'expectedValue' (true or false).";
            return false;
        }

        return true;
    }

    private static bool ValidateVisual(JsonElement root, out string? error)
    {
        error = null;
        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "Visual criteria payload must be an object.";
            return false;
        }

        foreach (JsonProperty _ in root.EnumerateObject())
        {
            error = "Visual criteria payload must be the empty object '{}'.";
            return false;
        }

        return true;
    }

    private static bool SetError(string message, out string? error)
    {
        error = message;
        return false;
    }

    private static NumericCriteria ParseNumeric(string json)
    {
        return JsonSerializer.Deserialize<NumericCriteria>(json, JsonOptions) ?? new NumericCriteria();
    }

    private static BooleanCriteria ParseBoolean(string json)
    {
        return JsonSerializer.Deserialize<BooleanCriteria>(json, JsonOptions) ?? new BooleanCriteria();
    }

    /// <summary>
    /// Internal DTO for Numeric acceptance criteria.
    /// </summary>
    private sealed record NumericCriteria
    {
        /// <summary>Gets the inclusive lower bound.</summary>
        public decimal? Min { get; init; }

        /// <summary>Gets the inclusive upper bound.</summary>
        public decimal? Max { get; init; }

        /// <summary>Gets the optional target value.</summary>
        public decimal? Target { get; init; }

        /// <summary>Gets the optional display decimal-place count (0-6).</summary>
        public int? DecimalPlaces { get; init; }
    }

    /// <summary>
    /// Internal DTO for Boolean acceptance criteria.
    /// </summary>
    private sealed record BooleanCriteria
    {
        /// <summary>Gets the expected boolean value.</summary>
        public bool ExpectedValue { get; init; }

        /// <summary>Gets the optional display label.</summary>
        public string? ExpectedLabel { get; init; }
    }
}
