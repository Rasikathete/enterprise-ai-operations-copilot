using System.Security.Claims;

namespace EnterpriseAI.Api.Security;

public static class UserClaimsExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id) ? id : Guid.Empty;
    }

    public static string GetEmail(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.Email) ?? user.FindFirstValue("email") ?? "unknown@enterprise.ai";

    public static string GetFullName(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.Name) ?? "User";

    public static string GetRole(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.Role) ?? "Employee";

    public static string GetDepartment(this ClaimsPrincipal user) =>
        user.FindFirstValue("department") ?? "General";
}
