using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QMarket.Api.Data;
using QMarket.Api.DTOs;
using QMarket.Api.Models;
using QMarket.Api.Services;

namespace QMarket.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly JwtTokenService _jwt;
    private readonly IOtpService _otp;
    private readonly IConfiguration _config;

    public AuthController(AppDbContext db, JwtTokenService jwt, IOtpService otp, IConfiguration config)
    {
        _db = db;
        _jwt = jwt;
        _otp = otp;
        _config = config;
    }

    // POST: api/auth/login — دخول الموظفين باسم المستخدم أو رقم الجوال + كلمة المرور
    [HttpPost("login")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest req)
    {
        User? user;
        if (!string.IsNullOrWhiteSpace(req.Username))
        {
            var uname = req.Username.Trim().ToLowerInvariant();
            user = await _db.Users.Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Username != "" && u.Username.ToLower() == uname);
        }
        else
        {
            var loginCandidates = PhoneRules.Candidates(req.Phone ?? "");
            user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => loginCandidates.Contains(u.Phone));
        }
        if (user is null || !user.IsActive || !PasswordHasher.Verify(req.Password, user.PasswordHash))
            return Unauthorized(new ApiError("اسم المستخدم أو كلمة المرور غير صحيحة"));

        int? customerId = await _db.Customers
            .Where(c => c.Phone == user.Phone)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync();

        var token = _jwt.CreateToken(user, customerId);
        return new LoginResponse(token, user.FullName, user.Role.Name, user.Id, customerId,
            Permissions: QMarket.Api.Services.Permissions.Parse(user.Permissions).ToList());
    }

    // POST: api/auth/request-otp — طلب رمز تحقق لرقم جوال (تسجيل زبون بالهاتف)
    [HttpPost("request-otp")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    public async Task<IActionResult> RequestOtp(RequestOtpRequest req)
    {
        var otpPhone = PhoneRules.NormalizeToLocal(req.Phone);
        if (otpPhone is null)
            return BadRequest(new ApiError(PhoneRules.InvalidMessage));

        await _otp.RequestOtpAsync(otpPhone);
        var delivery = _otp.TestMode ? "test" : _otp.WhatsAppDelivery ? "whatsapp" : "none";
        var message = _otp.WhatsAppDelivery ? "تم إرسال رمز التحقق إلى واتساب"
            : _otp.TestMode ? "وضع الاختبار: استخدم الرمز التجريبي"
            : "لا توجد قناة إرسال مفعّلة — فعّل WhatsApp:Enabled في إعدادات الخادم";
        return Ok(new { message, testMode = _otp.TestMode, delivery });
    }

    // POST: api/auth/verify-otp — تحقق وإنشاء حساب الزبون إن لم يوجد ثم إصدار JWT
    [HttpPost("verify-otp")]
    [AllowAnonymous]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("auth")]
    public async Task<ActionResult<LoginResponse>> VerifyOtp(VerifyOtpRequest req)
    {
        var phone = PhoneRules.NormalizeToLocal(req.Phone);
        if (phone is null)
            return BadRequest(new ApiError(PhoneRules.InvalidMessage));
        if (!await _otp.VerifyOtpAsync(phone, req.Code.Trim()))
            return Unauthorized(new ApiError("رمز التحقق غير صحيح أو منتهي"));

        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Phone == phone);
        if (customer is null)
        {
            customer = new Customer
            {
                Name = $"زبون {phone}",
                Phone = phone,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            _db.Customers.Add(customer);
            await _db.SaveChangesAsync();
        }

        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Phone == phone);
        if (user is null)
        {
            var customerRole = await _db.Roles.FirstAsync(r => r.Name == "Customer");
            user = new User
            {
                FullName = customer.Name,
                Phone = phone,
                PasswordHash = PasswordHasher.Hash(Guid.NewGuid().ToString("N")),
                RoleId = customerRole.Id,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            _db.Users.Add(user);
            await _db.SaveChangesAsync();
            user.Role = customerRole;
        }

        if (!user.IsActive) return Unauthorized(new ApiError("الحساب موقوف"));

        var token = _jwt.CreateToken(user, customer.Id);
        return new LoginResponse(token, user.FullName, user.Role.Name, user.Id, customer.Id);
    }

    // POST: api/auth/google — دخول الزبون بحساب Google (التحقق من idToken لدى Google)
    [HttpPost("google")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> GoogleLogin(GoogleLoginRequest req)
    {
        var clientId = _config["Google:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId))
            return StatusCode(503, new ApiError("دخول Google غير مفعّل بعد — يُضبط Google:ClientId في الخادم"));

        Google.Apis.Auth.GoogleJsonWebSignature.Payload payload;
        try
        {
            payload = await Google.Apis.Auth.GoogleJsonWebSignature.ValidateAsync(req.IdToken,
                new Google.Apis.Auth.GoogleJsonWebSignature.ValidationSettings { Audience = new[] { clientId } });
        }
        catch
        {
            return Unauthorized(new ApiError("تعذر التحقق من حساب Google"));
        }
        if (string.IsNullOrWhiteSpace(payload.Email) || !payload.EmailVerified)
            return Unauthorized(new ApiError("حساب Google بدون بريد موثّق"));

        var email = payload.Email.Trim().ToLowerInvariant();
        var name = string.IsNullOrWhiteSpace(payload.Name) ? email : payload.Name.Trim();

        var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Email == email);
        if (customer is null)
        {
            customer = new Customer { Name = name, Email = email, Phone = "", IsActive = true, CreatedAt = DateTime.UtcNow };
            _db.Customers.Add(customer);
            await _db.SaveChangesAsync();
        }
        if (!customer.IsActive) return Unauthorized(new ApiError("الحساب موقوف"));

        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Email == email);
        if (user is null)
        {
            var customerRole = await _db.Roles.FirstAsync(r => r.Name == "Customer");
            user = new User
            {
                FullName = customer.Name,
                Email = email,
                Phone = customer.Phone,
                PasswordHash = PasswordHasher.Hash(Guid.NewGuid().ToString("N")),
                RoleId = customerRole.Id,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            _db.Users.Add(user);
            await _db.SaveChangesAsync();
            user.Role = customerRole;
        }
        if (!user.IsActive) return Unauthorized(new ApiError("الحساب موقوف"));

        var token = _jwt.CreateToken(user, customer.Id);
        return new LoginResponse(token, user.FullName, user.Role.Name, user.Id, customer.Id,
            NeedsPhone: string.IsNullOrWhiteSpace(customer.Phone));
    }

    // PUT: api/auth/me/phone — الزبون يكمل رقم جواله بعد أول دخول بـ Google (للتوصيل والطلبات)
    [HttpPut("me/phone")]
    [Authorize]
    public async Task<IActionResult> SetMyPhone(SetPhoneRequest req)
    {
        var customerIdClaim = User.FindFirst("CustomerId")?.Value;
        if (customerIdClaim is null || !int.TryParse(customerIdClaim, out var customerId))
            return Forbid();
        var phone = PhoneRules.NormalizeToLocal(req.Phone);
        if (phone is null)
            return BadRequest(new ApiError(PhoneRules.InvalidMessage));

        var phoneCandidates = PhoneRules.Candidates(phone);
        var conflict = await _db.Customers.AnyAsync(c => phoneCandidates.Contains(c.Phone) && c.Id != customerId);
        if (conflict) return Conflict(new ApiError("رقم الجوال مستخدم في حساب آخر"));

        var customer = await _db.Customers.FindAsync(customerId);
        if (customer is null) return NotFound(new ApiError("الحساب غير موجود"));
        customer.Phone = phone;

        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        var user = await _db.Users.FindAsync(userId);
        if (user is not null) user.Phone = phone;

        await _db.SaveChangesAsync();
        return Ok(new { message = "تم حفظ رقم الجوال" });
    }
}
