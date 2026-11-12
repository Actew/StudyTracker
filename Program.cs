using System.Globalization;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using StudyTracker.API.DTOs;
using StudyTracker.API.Middleware;
using StudyTracker.API.Models;
using StudyTracker.API.OpenApi;
using StudyTracker.API.Security;
using StudyTracker.API.Services;

var builder = WebApplication.CreateBuilder(args);
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Jwt:Key en az 32 UTF-8 bayt olmalı; User Secrets veya ortam değişkeniyle ayarlayın.");

// Controller yapılarını dependency injection sistemine ekler.
builder.Services.AddControllersWithViews();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ApiErrors.Customize);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IStudyService, StudyService>();
builder.Services.AddScoped<CourseService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IStudySessionService, StudySessionService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(LoginProtection.RateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            // Use the actual peer address; do not trust arbitrary forwarded headers.
            context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = LoginProtection.RequestsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        context.HttpContext.Response.Headers.CacheControl = "no-store";
        await ApiErrors.Problem(context.HttpContext, 429, title: "Çok fazla giriş isteği.",
            detail: "Lütfen belirtilen bekleme süresinden sonra tekrar deneyin.")
            .ExecuteAsync(context.HttpContext);
    };
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(option =>
    {
        option.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            ValidateIssuerSigningKey = true,

            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],

            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey))
        };
        option.IncludeErrorDetails = false;
        option.Events = new JwtBearerEvents
        {
            OnChallenge = context =>
            {
                context.HandleResponse();
                context.Response.Headers.WWWAuthenticate = "Bearer";
                context.Response.Headers.CacheControl = "no-store";
                return ApiErrors.Problem(context.HttpContext, 401, title: "Oturum doğrulanamadı.",
                    detail: "Access token eksik, geçersiz veya süresi dolmuş.").ExecuteAsync(context.HttpContext);
            },
            OnForbidden = context => ApiErrors.Problem(context.HttpContext, 403,
                title: "Bu işlem için yetkiniz yok.").ExecuteAsync(context.HttpContext)
        };
    });
builder.Services.AddAuthorization();

// Swagger/OpenAPI servislerini ekler.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
    {
        options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
            Scheme = "Bearer",
            BearerFormat = "JWT",
            In = Microsoft.OpenApi.Models.ParameterLocation.Header,
            Description = "Yalnızca access token değerini girin; Bearer öneki otomatik eklenir."
        });
        options.OperationFilter<ApiResponseOperationFilter>();
        options.OperationFilter<StatisticsOperationFilter>();
        options.SchemaFilter<ProblemDetailsSchemaFilter>();
    });





builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

// AppDbContext'i dependency injection sistemine ekler.
var baseConnectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection yapılandırması bulunamadı.");

var connectionStringBuilder = new NpgsqlConnectionStringBuilder(baseConnectionString);
var databasePassword = builder.Configuration["Database:Password"];

if (!string.IsNullOrWhiteSpace(databasePassword))
{
    connectionStringBuilder.Password = databasePassword;
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionStringBuilder.ConnectionString));



// Credentialed CORS uses explicit HTTPS origins; an empty production list denies cross-origin access.
var frontendOrigins = builder.Configuration.GetSection("Frontend:AllowedOrigins").Get<string[]>()
    ?? Array.Empty<string>();
foreach (var origin in frontendOrigins)
{
    if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
        uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) ||
        origin != uri.GetLeftPart(UriPartial.Authority))
        throw new InvalidOperationException("Frontend:AllowedOrigins yalnızca açık HTTPS origin değerleri içermeli; yol, son / veya * kullanmayın.");
}
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        if (frontendOrigins.Length > 0) policy.WithOrigins(frontendOrigins);
        policy.AllowAnyHeader().AllowAnyMethod().AllowCredentials()
            .WithExposedHeaders("Retry-After");
    });
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";

    options.Cookie.Name = "__Host-studytracker-csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.Path = "/";
});


// AddScoped: Her HTTP isteği için bir tane StudyService nesnesi oluşturur.
// İstek boyunca aynı nesne kullanılır, istek bittiğinde yaşam süresi sona erer.
// AddTransient: Her ihtiyaç olduğunda yeni nesne oluşturur.
// AddSingleton: Uygulama boyunca tek bir nesne kullanır.
// DbContext kullanan servislerde genellikle AddScoped tercih edilir.
//Interface ekledik.

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseStatusCodePages(context => ApiErrors.WriteStatusAsync(context.HttpContext));

// Uygulama geliştirme ortamında çalışıyorsa Swagger arayüzünü etkinleştirir.
if (app.Environment.IsDevelopment())
{
    app.MapGet("/swagger/csrf.js", (HttpContext context) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        return Results.Text(SwaggerCsrf.Script, "application/javascript");
    }).ExcludeFromDescription();

    app.UseSwagger();

    app.UseSwaggerUI(options =>
    {
        // Swagger config contains security behavior; never reuse stale development config.
        options.CacheLifetime = null;
        var defaultIndex = options.IndexStream;
        var configVersion = typeof(AuthService).Assembly.ManifestModule.ModuleVersionId.ToString("N");
        options.IndexStream = () =>
        {
            using var index = defaultIndex();
            using var reader = new StreamReader(index);
            var html = reader.ReadToEnd().Replace("src=\"index.js\"",
                $"src=\"index.js?v={configVersion}\"");
            return new MemoryStream(Encoding.UTF8.GetBytes(html));
        };

        options.InjectJavascript($"/swagger/csrf.js?v={configVersion}");
        options.UseRequestInterceptor("(request) => { return window.studyTrackerCsrf(request); }");
    });
}


app.UseRouting();
app.UseCors("FrontendPolicy");
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/Auth", StringComparison.OrdinalIgnoreCase))
        context.Response.Headers.CacheControl = "no-store";
    await next(context);
});

// HTTP isteklerini HTTPS'e yönlendirir.
app.UseHttpsRedirection();

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();




// Controller endpoint'lerini uygulamaya bağlar.
app.MapGet("/health", async (HttpContext context, AppDbContext db, ILoggerFactory loggers, CancellationToken ct) =>
{
    try
    {
        if (await db.Database.CanConnectAsync(ct)) return Results.Ok(new HealthResponseDto("healthy"));
        loggers.CreateLogger("Health").LogWarning("Database health check failed.");
        return ApiErrors.Problem(context, 503, title: "Database unavailable");
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
    catch (Exception exception)
    {
        loggers.CreateLogger("Health").LogError(exception, "Unexpected database health check failure.");
        return ApiErrors.Problem(context, 503, title: "Database unavailable");
    }
}).AllowAnonymous().Produces<HealthResponseDto>(StatusCodes.Status200OK).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
app.MapControllers();

app.Run();
