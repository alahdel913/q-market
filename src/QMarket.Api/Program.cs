using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Threading.RateLimiting;
using QMarket.Api.Data;
using QMarket.Api.Hubs;
using QMarket.Api.Security;
using QMarket.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- قاعدة البيانات ----------
var provider = builder.Configuration["Database:Provider"] ?? "SqlServer";
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    if (string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase))
    {
        var path = builder.Configuration["Database:SqlitePath"] ?? "qmarket-dev.db";
        options.UseSqlite($"Data Source={path}");
    }
    else
    {
        options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"));
    }
    options.AddInterceptors(sp.GetRequiredService<AuditInterceptor>());
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditInterceptor>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddHttpClient();
builder.Services.AddScoped<WhatsAppOtpSender>();
builder.Services.AddScoped<IOtpService, OtpService>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<UserAccessService>();

// حد محاولات الدخول ورموز التحقق: 10 محاولات كل 15 دقيقة لكل عنوان IP
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0
            }));
});

// ---------- JWT ----------
var jwtKey = builder.Configuration["Jwt:Key"]!;
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(2)
        };
        // السماح بتمرير التوكن لـ SignalR عبر query string
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                    context.Token = accessToken;
                return Task.CompletedTask;
            },
            // فحص حي لكل طلب: الحساب موجود ومفعّل ونسخة الأمان تطابق التوكن (إلغاء الجلسات خلال ~45 ثانية)
            OnTokenValidated = async context =>
            {
                var idClaim = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(idClaim, out var userId))
                {
                    context.Fail("جلسة غير صالحة");
                    return;
                }
                var access = await context.HttpContext.RequestServices
                    .GetRequiredService<UserAccessService>().GetAsync(userId);
                var tokenVersion = context.Principal?.FindFirst("secver")?.Value;
                if (!access.Found || !access.IsActive
                    || tokenVersion != access.SecurityVersion.ToString())
                {
                    context.Fail("الجلسة ملغاة — سجل الدخول من جديد");
                }
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddSignalR();
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Q Market API - كيو ماركت",
        Version = "v1",
        Description = "الـ API المركزي لنظام إدارة سوبر ماركت كيو ماركت Q Market"
    });
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "أدخل توكن JWT"
    });
    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        [new Microsoft.OpenApi.Models.OpenApiSecurityScheme
        {
            Reference = new Microsoft.OpenApi.Models.OpenApiReference
            {
                Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                Id = "Bearer"
            }
        }] = Array.Empty<string>()
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowClients", policy => policy
        .AllowAnyHeader()
        .AllowAnyMethod()
        .SetIsOriginAllowed(_ => true)
        .AllowCredentials());
});

var app = builder.Build();

// ---------- فحوصات الإصدار (Release checks) ----------
if (app.Environment.IsProduction())
{
    if (app.Configuration.GetValue("Otp:TestMode", false))
        throw new InvalidOperationException("فحص الإصدار: Otp:TestMode يجب أن يكون false في الإنتاج (لا كود اختبار 123456).");

    var releaseJwtKey = app.Configuration["Jwt:Key"];
    if (string.IsNullOrWhiteSpace(releaseJwtKey) || releaseJwtKey.Contains("Change-Me"))
        throw new InvalidOperationException("فحص الإصدار: عيّن Jwt__Key كسرّ فريد عبر متغير بيئة قبل التشغيل في الإنتاج.");

    if (app.Configuration.GetValue("Seed:DefaultAdmin:Enabled", false))
        throw new InvalidOperationException("فحص الإصدار: Seed:DefaultAdmin:Enabled يجب أن يكون false في الإنتاج (لا مدير افتراضي).");
}

// ---------- تهيئة قاعدة البيانات والبيانات الأساسية ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase))
    {
        // وضع التطوير/الاختبار: إنشاء القاعدة تلقائياً
        db.Database.EnsureCreated();
    }
    DbSeeder.Seed(db, app.Configuration);
}

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Q Market API v1");
    c.RoutePrefix = "swagger";
});

app.UseCors("AllowClients");
app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications").RequireAuthorization();
app.MapGet("/", () => Results.Ok(new { name = "Q Market API", arabicName = "كيو ماركت", status = "running" }));

app.Run();
