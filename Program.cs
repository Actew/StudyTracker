using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using StudyTracker.API.Models;
using StudyTracker.API.Services;
using System.Text;
using StudyTracker.API.Middleware;
using Npgsql;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using StudyTracker.API.Security;

var builder = WebApplication.CreateBuilder(args);
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Jwt:Key en az 32 UTF-8 bayt olmalı; User Secrets veya ortam değişkeniyle ayarlayın.");

// Controller yapılarını dependency injection sistemine ekler.
builder.Services.AddControllersWithViews();

builder.Services.AddScoped<IStudyService, StudyService>();
builder.Services.AddScoped<CourseService>();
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

        await context.HttpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Çok fazla giriş isteği.",
            Detail = "Lütfen belirtilen bekleme süresinden sonra tekrar deneyin."
        }, cancellationToken: cancellationToken);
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
            ValidateIssuerSigningKey = true,

            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],

            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey))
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
        options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
        {
            {
                new Microsoft.OpenApi.Models.OpenApiSecurityScheme
                {
                    Reference = new Microsoft.OpenApi.Models.OpenApiReference
                    {
                        Type =  Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        });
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



builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy
            .WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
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

// Uygulama geliştirme ortamında çalışıyorsa Swagger arayüzünü etkinleştirir.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();

    app.UseSwaggerUI(options =>
    {
        options.UseRequestInterceptor("""
            (request) => {
                return (async () => {
                    const url = new URL(request.url, window.location.origin);
                    const method = (request.method || "GET").toUpperCase();

                    const isSameOrigin =
                        url.origin === window.location.origin;

                    const isAuthRequest =
                        url.pathname.toLowerCase().startsWith("/api/auth/");

                    const needsCsrf =
                        ["POST", "PUT", "PATCH", "DELETE"].includes(method);

                    if (!isSameOrigin || !isAuthRequest || !needsCsrf) {
                        return request;
                    }

                    const headers = new Headers(request.headers || {});
                    const authorization = headers.get("Authorization");

                    const csrfResponse = await fetch("/api/Auth/csrf", {
                        credentials: "same-origin",
                        cache: "no-store",
                        headers: authorization
                            ? { "Authorization": authorization }
                            : {}
                    });

                    if (!csrfResponse.ok) {
                        throw new Error("CSRF tokenı alınamadı.");
                    }

                    const data = await csrfResponse.json();

                    if (!data.csrfToken) {
                        throw new Error("CSRF cevabında token bulunamadı.");
                    }

                    request.headers = request.headers || {};
                    request.headers["X-CSRF-TOKEN"] = data.csrfToken;

                    return request;
                })();
            }
            """);
    });
}


app.UseRouting();
app.UseCors("FrontendPolicy");

// HTTP isteklerini HTTPS'e yönlendirir.
app.UseHttpsRedirection();

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();




// Controller endpoint'lerini uygulamaya bağlar.
app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
{
    try
    {
        return await db.Database.CanConnectAsync(ct)
            ? Results.Ok(new { status = "healthy" })
            : Results.Problem(statusCode: 503, title: "Database unavailable");
    }
    catch
    {
        return Results.Problem(statusCode: 503, title: "Database unavailable");
    }
}).AllowAnonymous();
app.MapControllers();

app.Run();
