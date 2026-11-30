using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Hubs;
using QMarket.Api.Models;
using QMarket.Api.Services;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private static readonly string[] ValidStatuses = { "New", "Preparing", "Ready", "Delivered", "Cancelled" };

    private readonly AppDbContext _db;
    private readonly IHubContext<NotificationHub> _hub;

    public OrdersController(AppDbContext db, IHubContext<NotificationHub> hub)
    {
        _db = db;
        _hub = hub;
    }

    // POST: api/orders — إنشاء طلب من التطبيق/الموقع (غير قابل للتكرار عبر OrderGuid)
    [HttpPost]
    [Authorize]
    public async Task<ActionResult<OrderDto>> CreateOrder(CreateOrderRequest req)
    {
        if (req.OrderGuid == Guid.Empty) return BadRequest(new ApiError("معرّف الطلب الفريد مطلوب"));
        if (req.Items.Count == 0) return BadRequest(new ApiError("الطلب بدون منتجات"));

        var existing = await _db.Orders.Include(o => o.Customer).Include(o => o.Details)
            .FirstOrDefaultAsync(o => o.OrderGuid == req.OrderGuid);
        if (existing is not null) return Ok(ToDto(existing));

        var customerId = GetCustomerId();
        if (customerId is null) return Unauthorized(new ApiError("حساب الزبون غير معروف"));

        var today = DateTime.UtcNow.Date;
        var productIds = req.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products.Where(p => productIds.Contains(p.Id) && p.IsActive).ToDictionaryAsync(p => p.Id);
        var offers = await _db.Offers
            .Where(o => o.IsActive && o.StartDate <= today && o.EndDate >= today && productIds.Contains(o.ProductId))
            .ToListAsync();

        var order = new Order
        {
            OrderGuid = req.OrderGuid,
            CustomerId = customerId.Value,
            OrderDate = DateTime.UtcNow,
            Status = "New",
            PaymentMethod = string.IsNullOrWhiteSpace(req.PaymentMethod) ? "CashOnDelivery" : req.PaymentMethod,
            FulfillmentType = string.IsNullOrWhiteSpace(req.FulfillmentType) ? "Delivery" : req.FulfillmentType,
            Address = req.Address,
            Latitude = req.Latitude,
            Longitude = req.Longitude,
            Notes = req.Notes,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var item in req.Items)
        {
            if (!products.TryGetValue(item.ProductId, out var product))
                return BadRequest(new ApiError($"المنتج رقم {item.ProductId} غير موجود"));
            if (item.Quantity <= 0) return BadRequest(new ApiError("الكمية يجب أن تكون أكبر من صفر"));

            var offer = offers.FirstOrDefault(o => o.ProductId == item.ProductId);
            var unitPrice = offer?.NewPrice ?? product.SalePrice;
            order.Details.Add(new OrderDetail
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = unitPrice,
                Quantity = item.Quantity,
                Total = unitPrice * item.Quantity
            });
        }

        order.SubTotal = order.Details.Sum(d => d.Total);

        // حساب سعر التوصيل بالمسافة (Haversine) إن توفرت الإحداثيات
        var settings = await _db.Settings.FirstAsync();
        if (order.FulfillmentType == "Delivery"
            && req.Latitude.HasValue && req.Longitude.HasValue
            && settings.StoreLatitude.HasValue && settings.StoreLongitude.HasValue)
        {
            var km = GeoMath.DistanceKm(settings.StoreLatitude.Value, settings.StoreLongitude.Value,
                req.Latitude.Value, req.Longitude.Value);
            order.DeliveryPrice = Math.Round((decimal)km * settings.DeliveryPricePerKm, 2);
        }

        order.Total = order.SubTotal + order.DeliveryPrice;
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        await _db.Entry(order).Reference(o => o.Customer).LoadAsync();
        var dto = ToDto(order);
        await _hub.Clients.All.SendAsync("OrderCreated", dto);
        await _hub.Clients.Group("role-Admin").SendAsync("OrderCreated", dto);
        return dto;
    }

    // GET: api/orders?status=&customerId=
    [HttpGet]
    [Authorize]
    public async Task<ActionResult<List<OrderDto>>> GetOrders([FromQuery] string? status, [FromQuery] int? customerId)
    {
        var query = _db.Orders.Include(o => o.Customer).Include(o => o.Details).AsQueryable();

        if (User.IsInRole("Customer"))
        {
            var myId = GetCustomerId();
            if (myId is null) return Unauthorized(new ApiError("حساب الزبون غير معروف"));
            query = query.Where(o => o.CustomerId == myId.Value);
        }
        else if (customerId.HasValue)
        {
            query = query.Where(o => o.CustomerId == customerId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(o => o.Status == status);
        var orders = await query.OrderByDescending(o => o.OrderDate).Take(300).ToListAsync();
        return orders.Select(ToDto).ToList();
    }

    // PUT: api/orders/{id}/status — جديد/قيد التجهيز/جاهز/تم التوصيل/ملغي
    [HttpPut("{id:long}/status")]
    [Authorize(Roles = "Admin,Cashier,Delivery")]
    public async Task<ActionResult<OrderDto>> UpdateOrderStatus(long id, UpdateOrderStatusRequest req)
    {
        if (!ValidStatuses.Contains(req.Status))
            return BadRequest(new ApiError("حالة غير صالحة؛ الحالات: New, Preparing, Ready, Delivered, Cancelled"));

        var order = await _db.Orders.Include(o => o.Customer).Include(o => o.Details).FirstOrDefaultAsync(o => o.Id == id);
        if (order is null) return NotFound(new ApiError("الطلب غير موجود"));

        order.Status = req.Status;
        await _db.SaveChangesAsync();

        var dto = ToDto(order);
        await _hub.Clients.All.SendAsync("OrderStatusChanged", dto);
        return dto;
    }

    // POST: api/orders/guest — طلب من الموقع بدون تسجيل دخول (اسم + جوال)
    [HttpPost("guest")]
    [AllowAnonymous]
    public async Task<ActionResult<OrderDto>> CreateGuestOrder(GuestOrderRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.Phone))
            return BadRequest(new ApiError("الاسم ورقم الجوال مطلوبان"));
        if (req.Items.Count == 0) return BadRequest(new ApiError("الطلب بدون منتجات"));

        var phone = req.Phone.Trim();
        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Phone == phone);
        if (customer is null)
        {
            customer = new Customer
            {
                Name = req.Name.Trim(), Phone = phone, Address = req.Address,
                Latitude = req.Latitude, Longitude = req.Longitude,
                IsActive = true, CreatedAt = DateTime.UtcNow
            };
            _db.Customers.Add(customer);
            await _db.SaveChangesAsync();
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(req.Address)) customer.Address = req.Address;
            if (req.Latitude.HasValue) customer.Latitude = req.Latitude;
            if (req.Longitude.HasValue) customer.Longitude = req.Longitude;
            await _db.SaveChangesAsync();
        }

        var inner = new CreateOrderRequest(req.OrderGuid, req.Items, req.Address,
            req.Latitude, req.Longitude, req.Notes, req.PaymentMethod, req.FulfillmentType);
        return await CreateOrderForCustomer(customer.Id, inner);
    }

    // POST: api/orders/{id}/reorder — اطلب نفس الطلب مرة ثانية
    [HttpPost("{id:long}/reorder")]
    [Authorize]
    public async Task<ActionResult<OrderDto>> Reorder(long id)
    {
        var original = await _db.Orders.Include(o => o.Details).FirstOrDefaultAsync(o => o.Id == id);
        if (original is null) return NotFound(new ApiError("الطلب الأصلي غير موجود"));

        var customerId = GetCustomerId();
        if (User.IsInRole("Customer") && customerId != original.CustomerId)
            return Forbid();

        var req = new CreateOrderRequest(Guid.NewGuid(),
            original.Details.Select(d => new OrderItemRequest(d.ProductId, d.Quantity)).ToList(),
            original.Address, original.Latitude, original.Longitude, original.Notes,
            original.PaymentMethod, original.FulfillmentType);
        return await CreateOrderForCustomer(original.CustomerId, req);
    }

    // POST: api/orders/{id}/rate — تقييم الطلب والمندوب بعد التوصيل
    [HttpPost("{id:long}/rate")]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> RateOrder(long id, RateOrderRequest req)
    {
        if (req.OrderStars is < 1 or > 5 || req.CourierStars is < 1 or > 5)
            return BadRequest(new ApiError("التقييم من 1 إلى 5"));

        var customerId = GetCustomerId();
        if (customerId is null) return Unauthorized(new ApiError("حساب الزبون غير معروف"));

        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id && o.CustomerId == customerId);
        if (order is null) return NotFound(new ApiError("الطلب غير موجود"));
        if (order.Status != "Delivered") return BadRequest(new ApiError("لا يمكن التقييم قبل التوصيل"));
        if (await _db.OrderRatings.AnyAsync(r => r.OrderId == id && r.CustomerId == customerId))
            return Conflict(new ApiError("قيّمت هذا الطلب مسبقاً"));

        _db.OrderRatings.Add(new OrderRating
        {
            OrderId = id, CustomerId = customerId.Value,
            OrderStars = req.OrderStars, CourierStars = req.CourierStars,
            Comment = req.Comment, CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        return Ok(new { message = "شكراً لتقييمك" });
    }

    private async Task<ActionResult<OrderDto>> CreateOrderForCustomer(int customerId, CreateOrderRequest req)
    {
        if (req.OrderGuid == Guid.Empty) return BadRequest(new ApiError("معرّف الطلب الفريد مطلوب"));
        if (req.Items.Count == 0) return BadRequest(new ApiError("الطلب بدون منتجات"));

        var existing = await _db.Orders.Include(o => o.Customer).Include(o => o.Details)
            .FirstOrDefaultAsync(o => o.OrderGuid == req.OrderGuid);
        if (existing is not null) return Ok(ToDto(existing));

        var today = DateTime.UtcNow.Date;
        var productIds = req.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products.Where(p => productIds.Contains(p.Id) && p.IsActive).ToDictionaryAsync(p => p.Id);
        var offers = await _db.Offers
            .Where(o => o.IsActive && o.StartDate <= today && o.EndDate >= today && productIds.Contains(o.ProductId))
            .ToListAsync();

        var order = new Order
        {
            OrderGuid = req.OrderGuid,
            CustomerId = customerId,
            OrderDate = DateTime.UtcNow,
            Status = "New",
            PaymentMethod = string.IsNullOrWhiteSpace(req.PaymentMethod) ? "CashOnDelivery" : req.PaymentMethod,
            FulfillmentType = string.IsNullOrWhiteSpace(req.FulfillmentType) ? "Delivery" : req.FulfillmentType,
            Address = req.Address,
            Latitude = req.Latitude,
            Longitude = req.Longitude,
            Notes = req.Notes,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var item in req.Items)
        {
            if (!products.TryGetValue(item.ProductId, out var product))
                return BadRequest(new ApiError($"المنتج رقم {item.ProductId} غير موجود"));
            if (item.Quantity <= 0) return BadRequest(new ApiError("الكمية يجب أن تكون أكبر من صفر"));

            var offer = offers.FirstOrDefault(o => o.ProductId == item.ProductId);
            var unitPrice = offer?.NewPrice ?? product.SalePrice;
            order.Details.Add(new OrderDetail
            {
                ProductId = product.Id,
                ProductName = product.Name,
                UnitPrice = unitPrice,
                Quantity = item.Quantity,
                Total = unitPrice * item.Quantity
            });
        }

        order.SubTotal = order.Details.Sum(d => d.Total);
        var settings = await _db.Settings.FirstAsync();
        if (order.FulfillmentType == "Delivery"
            && req.Latitude.HasValue && req.Longitude.HasValue
            && settings.StoreLatitude.HasValue && settings.StoreLongitude.HasValue)
        {
            var km = GeoMath.DistanceKm(settings.StoreLatitude.Value, settings.StoreLongitude.Value,
                req.Latitude.Value, req.Longitude.Value);
            order.DeliveryPrice = Math.Round((decimal)km * settings.DeliveryPricePerKm, 2);
        }
        order.Total = order.SubTotal + order.DeliveryPrice;

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        await _db.Entry(order).Reference(o => o.Customer).LoadAsync();
        var dto = ToDto(order);
        await _hub.Clients.All.SendAsync("OrderCreated", dto);
        return dto;
    }

    private int? GetCustomerId()
    {
        var claim = User.FindFirst("CustomerId")?.Value;
        return int.TryParse(claim, out var id) ? id : null;
    }

    private static OrderDto ToDto(Order o) => new(
        o.Id, o.OrderGuid, o.CustomerId, o.Customer.Name, o.Customer.Phone,
        o.OrderDate, o.Status, o.SubTotal, o.DeliveryPrice, o.Total,
        o.Address, o.Latitude, o.Longitude, o.Notes,
        o.Details.Select(d => new OrderDetailDto(d.ProductId, d.ProductName, d.UnitPrice, d.Quantity, d.Total)).ToList(),
        o.PaymentMethod, o.FulfillmentType);
}
