using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Monburan.Web.Data;

namespace Monburan.Web.Services;

public sealed class SubmissionModeratorAccess(IAuthorizationService auth,
    IDbContextFactory<ApplicationDbContext> factory, IOptionsMonitor<SecurityOptions> security)
{
    // A sessão do navegador e o bearer podem sobreviver à remoção do papel.
    public async Task<bool> CanReviewAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        if (FeatureFlagService.UserIdOf(principal) is not { } actor || actor == Guid.Empty ||
            !(await auth.AuthorizeAsync(principal, "AdminOnly")).Succeeded) return false;
        await using var db = await factory.CreateDbContextAsync(ct);
        var requireTwoFactor = security.CurrentValue.RequireTwoFactorForAdmins;
        return await (from user in db.Users.AsNoTracking()
                      join membership in db.UserRoles on user.Id equals membership.UserId
                      join role in db.Roles on membership.RoleId equals role.Id
                      where user.Id == actor && user.IsActive && role.NormalizedName == "ADMIN"
                          && (!requireTwoFactor || user.TwoFactorEnabled)
                      select user.Id).AnyAsync(ct);
    }
}
