using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using QMarket.Api.Services;

namespace QMarket.Api.Security;

/// <summary>
/// فلتر تفويض بمفتاح صلاحية: [RequirePermission("purchases.manage")]
/// فلتر MVC مباشر (يعمل دائمًا مع [Authorize]): يفحص الصلاحيات الحية للمستخدم من الخادم.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public class RequirePermissionAttribute : Attribute, IAsyncAuthorizationFilter
{
    public string Key { get; }
    public RequirePermissionAttribute(string key) => Key = key;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedObjectResult(new QMarket.Api.DTOs.ApiError("الجلسة غير صالحة"));
            return;
        }
        var idClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(idClaim, out var userId))
        {
            context.Result = new ForbidResult();
            return;
        }

        var access = await context.HttpContext.RequestServices
            .GetRequiredService<UserAccessService>().GetAsync(userId);
        if (!access.Found || !access.IsActive)
        {
            context.Result = new UnauthorizedObjectResult(new QMarket.Api.DTOs.ApiError("الحساب موقوف — سجل الدخول من جديد"));
            return;
        }

        // المدير يملك كل الصلاحيات دائمًا
        if (access.Role != "Admin" && !access.Permissions.Contains(Key))
            context.Result = new ObjectResult(new QMarket.Api.DTOs.ApiError("لا تملك هذه الصلاحية")) { StatusCode = 403 };
    }
}
