using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using StudyTracker.API.Models;
using StudyTracker.API.Services;
using System.Text;
using StudyTracker.API.Middleware;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Controller yapılarını dependency injection sistemine ekler.
builder.Services.AddControllers();

builder.Services.AddScoped<IStudyService, StudyService>();
builder.Services.AddScoped<IStudySessionService, StudySessionService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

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
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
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
            Description = " Token'ı şu formatta girin: Bearer {token}"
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
    app.UseSwaggerUI();
}


app.UseCors("FrontendPolicy");

// HTTP isteklerini HTTPS'e yönlendirir.
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();




// Controller endpoint'lerini uygulamaya bağlar.
app.MapControllers();

app.Run();
