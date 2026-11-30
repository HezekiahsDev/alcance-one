namespace AlcanceOne.Application.Authorization;

public interface IPermissionService
{
    Task<IReadOnlySet<string>> GetPermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> HasPermissionAsync(
        Guid userId,
        string permissionKey,
        CancellationToken cancellationToken = default);

    void Invalidate(Guid userId);
}
