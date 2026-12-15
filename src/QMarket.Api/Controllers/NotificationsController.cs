using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Hubs;
using QMarket.Api.Models;

using QMarket.Api.Security;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IHubContext<NotificationHub> _hub;

    public NotificationsController(AppDbContext db, IHubContext<NotificationHub> hub)
    {
        _db = db;
        _hub = hub;
    }

    // GET: api/notifications — إشعارات دور المستخدم الحالي
    [HttpGet]
    public async Task<ActionResult<List<NotificationDto>>> GetNotifications()
    {
        var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
        return await _db.Notifications
            .Where(n => n.TargetRole == null || n.TargetRole == role)
            .OrderByDescending(n => n.CreatedAt)
            .Take(100)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Body, n.CreatedAt, n.IsRead))
            .ToListAsync();
    }

    // POST: api/notifications/send — إرسال إشعار (مدير) مع بث فوري عبر SignalR
    [HttpPost("send")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SendNotification(SendNotificationRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Title) || string.IsNullOrWhiteSpace(req.Body))
            return BadRequest(new ApiError("العنوان والنص مطلوبان"));

        var notification = new Notification
        {
            Title = req.Title.Trim(), Body = req.Body.Trim(),
            TargetRole = string.IsNullOrWhiteSpace(req.TargetRole) ? null : req.TargetRole,
            CreatedAt = DateTime.UtcNow
        };
        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync();

        var dto = new NotificationDto(notification.Id, notification.Title, notification.Body, notification.CreatedAt, false);
        if (notification.TargetRole is null)
            await _hub.Clients.All.SendAsync("NotificationReceived", dto);
        else
            await _hub.Clients.Group($"role-{notification.TargetRole}").SendAsync("NotificationReceived", dto);

        return Ok(dto);
    }
}
