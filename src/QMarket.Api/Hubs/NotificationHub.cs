using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace QMarket.Api.Hubs;

/// <summary>
/// بث فوري للتحديثات: الطلبات الجديدة، تغيّر حالة الطلب، العروض، الإعدادات، الإشعارات.
/// أسماء الأحداث: OrderCreated, OrderStatusChanged, OfferChanged, SettingsChanged, NotificationReceived
/// </summary>
[Authorize]
public class NotificationHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        // مجموعات الملكية التلقائية من التوكن: user-{id} و customer-{customerId}
        var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!string.IsNullOrWhiteSpace(userId))
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user-{userId}");
        var customerId = Context.User?.FindFirst("CustomerId")?.Value;
        if (!string.IsNullOrWhiteSpace(customerId))
            await Groups.AddToGroupAsync(Context.ConnectionId, $"customer-{customerId}");
        await base.OnConnectedAsync();
    }

    // الاشتراك في مجموعة الدور الفعلي من التوكن فقط، لا من مدخل العميل
    public async Task JoinRoleGroup(string role)
    {
        var actualRole = Context.User?.FindFirst(ClaimTypes.Role)?.Value;
        if (string.IsNullOrWhiteSpace(role) || actualRole is null || role != actualRole)
            throw new HubException("غير مصرح بالانضمام لهذه المجموعة");
        await Groups.AddToGroupAsync(Context.ConnectionId, $"role-{actualRole}");
    }

    public async Task LeaveRoleGroup(string role)
    {
        var actualRole = Context.User?.FindFirst(ClaimTypes.Role)?.Value;
        if (!string.IsNullOrWhiteSpace(role) && actualRole is not null && role == actualRole)
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"role-{actualRole}");
    }
}
