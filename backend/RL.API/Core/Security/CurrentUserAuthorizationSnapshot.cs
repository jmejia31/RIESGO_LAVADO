namespace RL.API.Core.Security;

/// <summary>
/// Current authorization state read from the authoritative identity tables.
/// The snapshot is intentionally request-scoped so module revocations apply
/// on the next protected request without waiting for the JWT to expire.
/// </summary>
public sealed record CurrentUserAuthorizationSnapshot(
    bool UserIsActive,
    IReadOnlyCollection<int> ActiveModuleIds);

public interface ICurrentUserAuthorizationStore
{
    Task<CurrentUserAuthorizationSnapshot?> GetCurrentAsync(
        long userId,
        CancellationToken cancellationToken = default);
}
