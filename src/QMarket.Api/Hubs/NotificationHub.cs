using Microsoft.AspNetCore.SignalR;

namespace QMarket.Api.Hubs;

/// <summary>
/// بث فوري للتحديثات: الطلبات الجديدة، تغيّر حالة الطلب، العروض، الإعدادات، الإشعارات.
/// أسماء الأحداث: OrderCreated, OrderStatusChanged, OfferChanged, SettingsChanged, NotificationReceived
/// </summary>
public class NotificationHub : Hub
{
    public async Task JoinRoleGroup(string role)
    {
        if (!string.IsNullOrWhiteSpace(role))
            await Groups.AddToGroupAsync(Context.ConnectionId, $"role-{role}");
    }

    public async Task LeaveRoleGroup(string role)
    {
        if (!string.IsNullOrWhiteSpace(role))
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"role-{role}");
    }
}
