using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Hubs;
using QMarket.Api.Models;
using QMarket.Api.Security;
using QMarket.Api.Services;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private static readonly string[] ValidStatuses = { "New", "Preparing", "Ready", "OutForDelivery", "Delivered", "Cancelled" };
    private static readonly string[] ReceiptExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    private readonly AppDbContext _db;
    private readonly IHubContext<NotificationHub> _hub;
    private readonly QMarket.Api.Services.UserAccessService _access;
    private readonly IWebHostEnvironment _env;

    public OrdersController(AppDbContext db, IHubContext<NotificationHub> hub, QMarket.Api.Services.UserAccessService access, IWebHostEnvironment env)
    {
        _db = db;
        _hub = hub;
        _access = access;
        _env = env;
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
            FulfillmentType = string.IsNullOrWhiteSpace(req.FulfillmentType) ? "Delivery" : req.FulfillmentType,
            Address = req.Address,
            Latitude = req.Latitude,
            Longitude = req.Longitude,
            Notes = req.Notes,
            CreatedAt = DateTime.UtcNow
        };
        var paymentError = await ApplyPaymentAsync(order, req.PaymentMethod, req.PaymentChannel, req.CollectionAccountId);
        if (paymentError is not null) return BadRequest(new ApiError(paymentError));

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
        await _hub.Clients.Groups("role-Admin", "role-Cashier").SendAsync("OrderCreated", dto);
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
        else if (User.IsInRole("Delivery") && !User.IsInRole("Admin"))
        {
            // الموصل يرى: طلبات مُسندة إليه، أو طلبات Ready لم يُسندها أحد بعد (متاحة للاستلام)
            var uid = GetUserId();
            if (uid is null) return Unauthorized(new ApiError("الحساب غير معروف"));
            var assignedOrderIds = _db.Deliveries.Select(d => d.OrderId);
            var myOrderIds = _db.Deliveries.Where(d => d.DeliveryUserId == uid.Value).Select(d => d.OrderId);
            query = query.Where(o => myOrderIds.Contains(o.Id)
                || (o.Status == "Ready" && !assignedOrderIds.Contains(o.Id)));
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
    // الطاقم: صلاحية orders.manage. الموصل: صلاحية delivery.manage وطلب مُسند إليه فقط.
    [HttpPut("{id:long}/status")]
    [Authorize]
    public async Task<ActionResult<OrderDto>> UpdateOrderStatus(long id, UpdateOrderStatusRequest req)
    {
        if (!ValidStatuses.Contains(req.Status))
            return BadRequest(new ApiError("حالة غير صالحة؛ الحالات: New, Preparing, Ready, Delivered, Cancelled"));

        var order = await _db.Orders.Include(o => o.Customer).Include(o => o.Details).FirstOrDefaultAsync(o => o.Id == id);
        if (order is null) return NotFound(new ApiError("الطلب غير موجود"));

        var uid = GetUserId();
        if (uid is null) return Unauthorized(new ApiError("الحساب غير معروف"));
        var access = await _access.GetAsync(uid.Value);
        var canManage = access.Role == "Admin" || access.Permissions.Contains(QMarket.Api.Services.Permissions.OrdersManage);
        if (!canManage)
        {
            if (!access.Permissions.Contains(QMarket.Api.Services.Permissions.DeliveryManage))
                return StatusCode(403, new ApiError("لا تملك صلاحية إدارة الطلبات"));
            // التقاط المندوب لطلب جاهز لم يُسند لأحد بعد (يسند لنفسه)
            var delivery = await _db.Deliveries.FirstOrDefaultAsync(d => d.OrderId == order.Id);
            var isSelfPickup = req.Status == "OutForDelivery" && order.Status == "Ready"
                && (delivery is null || delivery.DeliveryUserId is null);
            if (!isSelfPickup && delivery?.DeliveryUserId != uid.Value)
                return StatusCode(403, new ApiError("هذا الطلب غير مُسند إليك"));
        }

        // استلام المندوب للطلب يسنده إليه (ينشئ سجل التوصيل إن لم يوجد)
        if (req.Status == "OutForDelivery")
        {
            var delivery = await _db.Deliveries.FirstOrDefaultAsync(d => d.OrderId == order.Id);
            if (delivery is null)
            {
                _db.Deliveries.Add(new Delivery
                {
                    OrderId = order.Id,
                    DeliveryUserId = uid.Value,
                    Status = "OutForDelivery",
                    DeliveryPrice = order.DeliveryPrice,
                    AssignedAt = DateTime.UtcNow
                });
            }
            else
            {
                delivery.DeliveryUserId ??= uid.Value;
                delivery.Status = "OutForDelivery";
            }
        }
        else if (req.Status == "Delivered")
        {
            var delivery = await _db.Deliveries.FirstOrDefaultAsync(d => d.OrderId == order.Id);
            if (delivery is not null)
            {
                delivery.Status = "Delivered";
                delivery.DeliveredAt = DateTime.UtcNow;
            }
        }

        order.Status = req.Status;
        await _db.SaveChangesAsync();

        var dto = ToDto(order);
        // الطاقم (مدير/كاشير) يستقبل الحمولة الكاملة
        await _hub.Clients.Groups("role-Admin", "role-Cashier").SendAsync("OrderStatusChanged", dto);
        // الموصل المُسند إليه الطلب فقط
        var deliveryUserId = await _db.Deliveries.Where(d => d.OrderId == order.Id)
            .Select(d => d.DeliveryUserId).FirstOrDefaultAsync();
        if (deliveryUserId.HasValue)
            await _hub.Clients.Group($"user-{deliveryUserId.Value}").SendAsync("OrderStatusChanged", dto);
        // الزبون صاحب الطلب يستقبل حدًا أدنى من البيانات (بدون بيانات شخصية إضافية)
        await _hub.Clients.Group($"customer-{order.CustomerId}").SendAsync("OrderStatusChanged",
            new { order.Id, order.OrderGuid, order.Status });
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

        var phone = PhoneRules.NormalizeToLocal(req.Phone);
        if (phone is null) return BadRequest(new ApiError(PhoneRules.InvalidMessage));
        var guestCandidates = PhoneRules.Candidates(phone);
        var customer = await _db.Customers.FirstOrDefaultAsync(c => guestCandidates.Contains(c.Phone));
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
            req.Latitude, req.Longitude, req.Notes, req.PaymentMethod, req.FulfillmentType,
            req.PaymentChannel, req.CollectionAccountId);
        var result = await CreateOrderForCustomer(customer.Id, inner);
        // منع الاستطلاع: لا نرجّع بيانات الزبون المخزنة لمن أدخل رقمه فقط؛ نرجّع ما أدخله هو
        OrderDto Sanitize(OrderDto dto) => dto with { CustomerName = req.Name.Trim(),
            Address = req.Address, Latitude = req.Latitude, Longitude = req.Longitude };
        if (result.Value is OrderDto dtoVal) return Sanitize(dtoVal);
        if (result.Result is ObjectResult { Value: OrderDto dtoObj } robj)
            return new ObjectResult(Sanitize(dtoObj)) { StatusCode = robj.StatusCode ?? 200 };
        return result;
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
            original.PaymentMethod, original.FulfillmentType,
            original.PaymentChannel, original.CollectionAccountId);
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

        var isDelivery = string.IsNullOrWhiteSpace(req.FulfillmentType) || req.FulfillmentType == "Delivery";
        if (isDelivery)
        {
            // التوصيل يتطلب: جوال يمني صحيح على حساب الزبون + موقع منزل محدد على الخريطة
            var customerPhone = await _db.Customers.Where(c => c.Id == customerId).Select(c => c.Phone).FirstOrDefaultAsync();
            if (string.IsNullOrWhiteSpace(customerPhone) || PhoneRules.NormalizeToLocal(customerPhone) is null)
                return BadRequest(new ApiError("رقم جوال يمني صحيح مطلوب لطلب التوصيل"));
            if (!req.Latitude.HasValue || !req.Longitude.HasValue
                || req.Latitude is < -90 or > 90 || req.Longitude is < -180 or > 180)
                return BadRequest(new ApiError("حدد موقع المنزل على الخريطة لطلب التوصيل"));
        }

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
            FulfillmentType = string.IsNullOrWhiteSpace(req.FulfillmentType) ? "Delivery" : req.FulfillmentType,
            Address = req.Address,
            Latitude = req.Latitude,
            Longitude = req.Longitude,
            Notes = req.Notes,
            CreatedAt = DateTime.UtcNow
        };
        var paymentError = await ApplyPaymentAsync(order, req.PaymentMethod, req.PaymentChannel, req.CollectionAccountId);
        if (paymentError is not null) return BadRequest(new ApiError(paymentError));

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
        await _hub.Clients.Groups("role-Admin", "role-Cashier").SendAsync("OrderCreated", dto);
        return dto;
    }

    private int? GetUserId()
    {
        var claim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        return int.TryParse(claim, out var id) ? id : null;
    }

    private int? GetCustomerId()
    {
        var claim = User.FindFirst("CustomerId")?.Value;
        return int.TryParse(claim, out var id) ? id : null;
    }

    // ---------- إشعارات التحويل وحالة الدفع ----------

    // POST: api/orders/{id}/receipt — إرفاق صورة إشعار التحويل (الزبون صاحب الطلب أو الطاقم)
    // الإشعار إثبات للمراجعة فقط ولا يجعل الطلب مدفوعا تلقائيا.
    [HttpPost("{id:long}/receipt")]
    [Authorize]
    [RequestSizeLimit(10_000_000)]
    public async Task<ActionResult<OrderDto>> UploadReceipt(long id, IFormFile file)
    {
        var order = await _db.Orders.Include(o => o.Customer).Include(o => o.Details).FirstOrDefaultAsync(o => o.Id == id);
        if (order is null) return NotFound(new ApiError("الطلب غير موجود"));

        var cid = GetCustomerId();
        if (!(cid.HasValue && order.CustomerId == cid.Value))
        {
            var uid = GetUserId();
            if (uid is null) return Unauthorized(new ApiError("الحساب غير معروف"));
            var access = await _access.GetAsync(uid.Value);
            if (access.Role != "Admin"
                && !access.Permissions.Contains(QMarket.Api.Services.Permissions.OrdersManage)
                && !access.Permissions.Contains(QMarket.Api.Services.Permissions.PaymentsVerify))
                return StatusCode(403, new ApiError("لا تملك صلاحية إرفاق إشعار لهذا الطلب"));
        }
        return await SaveReceiptAsync(order, file);
    }

    // POST: api/orders/guest/{guid}/receipt — زبون الموقع بدون حساب يرفق الإشعار بالمعرف الفريد للطلب
    [HttpPost("guest/{guid:guid}/receipt")]
    [AllowAnonymous]
    [RequestSizeLimit(10_000_000)]
    public async Task<ActionResult<OrderDto>> UploadGuestReceipt(Guid guid, IFormFile file)
    {
        var order = await _db.Orders.Include(o => o.Customer).Include(o => o.Details).FirstOrDefaultAsync(o => o.OrderGuid == guid);
        if (order is null) return NotFound(new ApiError("الطلب غير موجود"));
        return await SaveReceiptAsync(order, file);
    }

    private async Task<ActionResult<OrderDto>> SaveReceiptAsync(Order order, IFormFile file)
    {
        if (file is null || file.Length == 0) return BadRequest(new ApiError("صورة الإشعار مطلوبة"));
        if (order.PaymentChannel != "Transfer")
            return BadRequest(new ApiError("الإشعار مخصص لطلبات التحويل إلى محفظة أو حساب بنكي"));
        if (order.PaymentStatus == "Verified")
            return BadRequest(new ApiError("تم تأكيد دفع هذا الطلب مسبقا"));
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!ReceiptExtensions.Contains(ext)) return BadRequest(new ApiError("صيغة الصورة غير مدعومة"));
        // تحقق من محتوى الملف فعليا (بايتات التوقيع) وليس الامتداد فقط
        await using (var probe = file.OpenReadStream())
        {
            var head = new byte[12];
            var read = await probe.ReadAsync(head, 0, head.Length);
            var isJpeg = read >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF;
            var isPng = read >= 8 && head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47;
            var isWebp = read >= 12 && head[0] == 0x52 && head[1] == 0x49 && head[2] == 0x46 && head[3] == 0x46
                && head[8] == 0x57 && head[9] == 0x45 && head[10] == 0x42 && head[11] == 0x50;
            if (!isJpeg && !isPng && !isWebp)
                return BadRequest(new ApiError("محتوى الملف ليس صورة صالحة"));
        }

        // تخزين خاص (خارج wwwroot): الإشعار مستند مالي لا يُعرض علنيا
        var dir = Path.Combine(_env.ContentRootPath, "App_Data", "receipts");
        Directory.CreateDirectory(dir);
        var fileName = $"r{order.Id}-{Guid.NewGuid():N}{ext}";
        await using (var stream = System.IO.File.Create(Path.Combine(dir, fileName)))
            await file.CopyToAsync(stream);

        order.ReceiptImagePath = fileName;
        order.PaymentStatus = "PendingVerification";
        order.PaymentVerifiedByUserId = null;
        order.PaymentVerifiedAt = null;
        order.PaymentNote = null;
        await _db.SaveChangesAsync();

        var dto = ToDto(order);
        await _hub.Clients.Groups("role-Admin", "role-Cashier").SendAsync("OrderStatusChanged", dto);
        return dto;
    }

    // GET: api/orders/{id}/receipt/image — عرض الإشعار: الطاقم المخوّل أو الزبون صاحب الطلب فقط
    [HttpGet("{id:long}/receipt/image")]
    [Authorize]
    public async Task<IActionResult> GetReceiptImage(long id)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == id);
        if (order is null || order.ReceiptImagePath is null) return NotFound(new ApiError("لا يوجد إشعار لهذا الطلب"));

        var cid = GetCustomerId();
        if (!(cid.HasValue && order.CustomerId == cid.Value))
        {
            var uid = GetUserId();
            if (uid is null) return Unauthorized(new ApiError("الحساب غير معروف"));
            var access = await _access.GetAsync(uid.Value);
            if (access.Role != "Admin"
                && !access.Permissions.Contains(QMarket.Api.Services.Permissions.OrdersManage)
                && !access.Permissions.Contains(QMarket.Api.Services.Permissions.PaymentsVerify))
                return StatusCode(403, new ApiError("لا تملك صلاحية عرض إشعار هذا الطلب"));
        }
        return ReceiptFile(order);
    }

    // GET: api/orders/guest/{guid}/receipt/image — زبون الموقع يعرض إشعاره بالمعرف الفريد
    [HttpGet("guest/{guid:guid}/receipt/image")]
    [AllowAnonymous]
    public async Task<IActionResult> GetGuestReceiptImage(Guid guid)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.OrderGuid == guid);
        if (order is null || order.ReceiptImagePath is null) return NotFound(new ApiError("لا يوجد إشعار لهذا الطلب"));
        return ReceiptFile(order);
    }

    private IActionResult ReceiptFile(Order order)
    {
        var fullPath = Path.Combine(_env.ContentRootPath, "App_Data", "receipts", order.ReceiptImagePath!);
        if (!System.IO.File.Exists(fullPath)) return NotFound(new ApiError("ملف الإشعار غير موجود على الخادم"));
        var contentType = Path.GetExtension(fullPath).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };
        return PhysicalFile(fullPath, contentType);
    }

    // PUT: api/orders/{id}/payment-status — تأكيد الدفع بعد التحقق من استلام المبلغ فعليا
    // الطاقم: صلاحية payments.verify (Verified/Rejected). المندوب: تحصيل الكاش لطلبه المُسند (CollectedByCourier).
    [HttpPut("{id:long}/payment-status")]
    [Authorize]
    public async Task<ActionResult<OrderDto>> UpdatePaymentStatus(long id, UpdatePaymentStatusRequest req)
    {
        var order = await _db.Orders.Include(o => o.Customer).Include(o => o.Details).FirstOrDefaultAsync(o => o.Id == id);
        if (order is null) return NotFound(new ApiError("الطلب غير موجود"));
        var uid = GetUserId();
        if (uid is null) return Unauthorized(new ApiError("الحساب غير معروف"));
        var access = await _access.GetAsync(uid.Value);

        if (req.PaymentStatus == "CollectedByCourier")
        {
            // المندوب هو العامل الذي استلم المبلغ كاشا من الزبون: تأكيده = الطلب مدفوع (Verified)
            // يتطلب: إسناد الطلب للمندوب + صلاحية تأكيد الدفع payments.verify التي يمنحها الأدمن
            if (!access.Permissions.Contains(QMarket.Api.Services.Permissions.DeliveryManage))
                return StatusCode(403, new ApiError("تحصيل الكاش للمندوب المُسند فقط"));
            if (access.Role != "Admin" && !access.Permissions.Contains(QMarket.Api.Services.Permissions.PaymentsVerify))
                return StatusCode(403, new ApiError("لا تملك صلاحية تأكيد الدفع؛ يمنحها المدير"));
            var assigned = await _db.Deliveries.AnyAsync(d => d.OrderId == order.Id && d.DeliveryUserId == uid.Value);
            if (!assigned) return StatusCode(403, new ApiError("هذا الطلب غير مُسند إليك"));
            if (order.PaymentMethod != "CashOnDelivery" || order.PaymentChannel != "Cash")
                return BadRequest(new ApiError("تحصيل الكاش مخصص لطلبات الدفع عند الاستلام كاش"));
            if (order.PaymentStatus == "Verified") return BadRequest(new ApiError("تم تأكيد دفع هذا الطلب مسبقا"));
            order.PaymentStatus = "Verified";
            order.PaymentNote = "حصّلها المندوب كاشا عند التسليم";
        }
        else if (req.PaymentStatus is "Verified" or "Rejected")
        {
            if (access.Role != "Admin" && !access.Permissions.Contains(QMarket.Api.Services.Permissions.PaymentsVerify))
                return StatusCode(403, new ApiError("لا تملك صلاحية تأكيد الدفع"));
            if (order.PaymentStatus != "PendingVerification")
                return BadRequest(new ApiError("لا يمكن تأكيد الدفع قبل رفع إشعار التحويل"));
            order.PaymentStatus = req.PaymentStatus;
            order.PaymentNote = req.Note;
        }
        else
        {
            return BadRequest(new ApiError("حالة دفع غير صالحة؛ الحالات: Verified, Rejected, CollectedByCourier"));
        }

        order.PaymentVerifiedByUserId = uid.Value;
        order.PaymentVerifiedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        var dto = ToDto(order);
        await _hub.Clients.Groups("role-Admin", "role-Cashier").SendAsync("OrderStatusChanged", dto);
        await _hub.Clients.Group($"customer-{order.CustomerId}").SendAsync("OrderStatusChanged",
            new { order.Id, order.OrderGuid, order.Status, order.PaymentStatus });
        return dto;
    }

    // طريقة الدفع وقناة التحصيل: مسبق = تحويل لحساب تحصيل فعّال؛ عند الاستلام = كاش أو تحويل
    private async Task<string?> ApplyPaymentAsync(Order order, string? paymentMethod, string? channel, int? accountId)
    {
        order.PaymentMethod = paymentMethod == "Prepaid" ? "Prepaid" : "CashOnDelivery";
        var ch = order.PaymentMethod == "Prepaid" ? "Transfer" : (channel == "Transfer" ? "Transfer" : "Cash");
        if (ch == "Transfer")
        {
            if (!accountId.HasValue) return "اختر المحفظة أو الحساب البنكي للتحويل";
            var acc = await _db.CollectionAccounts.FirstOrDefaultAsync(a => a.Id == accountId.Value && a.IsActive);
            if (acc is null) return "حساب التحصيل المحدد غير متوفر";
            order.CollectionAccountId = acc.Id;
        }
        order.PaymentChannel = ch;
        order.PaymentStatus = "Unpaid";
        return null;
    }

    private static OrderDto ToDto(Order o) => new(
        o.Id, o.OrderGuid, o.CustomerId, o.Customer.Name, o.Customer.Phone,
        o.OrderDate, o.Status, o.SubTotal, o.DeliveryPrice, o.Total,
        o.Address, o.Latitude, o.Longitude, o.Notes,
        o.Details.Select(d => new OrderDetailDto(d.ProductId, d.ProductName, d.UnitPrice, d.Quantity, d.Total)).ToList(),
        o.PaymentMethod, o.FulfillmentType,
        o.PaymentChannel, o.CollectionAccountId,
        o.ReceiptImagePath is null ? null : $"/api/orders/{o.Id}/receipt/image", o.PaymentStatus,
        o.PaymentVerifiedByUserId, o.PaymentVerifiedAt, o.PaymentNote);
}
