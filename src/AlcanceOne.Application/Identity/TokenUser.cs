using AlcanceOne.Domain.Common;
using AlcanceOne.Domain.Identity;

namespace AlcanceOne.Application.Identity;

public sealed record TokenUser(
    Guid Id,
    string Email,
    string DisplayName,
    UserScope Scope,
    Guid? TenantId,
    UserStatus Status);
