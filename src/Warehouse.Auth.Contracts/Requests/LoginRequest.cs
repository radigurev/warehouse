namespace Warehouse.Auth.Contracts;

/// <summary>
/// Request payload for user authentication.
/// </summary>
public sealed record LoginRequest
{
    /// <summary>
    /// Gets the username.
    /// </summary>
    public required string Username { get; init; }

    /// <summary>
    /// Gets the password.
    /// </summary>
    public required string Password { get; init; }
}
