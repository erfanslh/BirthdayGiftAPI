using BirthdayApp;
using BirthdayApp.AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Middlewares;
using BirthdayApp.Model;
using BirthdayApp.Options;
using BirthdayApp.Repository;
using BirthdayApp.Seed;
using BirthdayApp.Services;
using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();


#region FluentValidation_Config

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

#endregion

#region Swagger Configurations

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new() { Title = "Birthday APP", Version = "v1" });

    options.MapType<DateOnly>(() => new Microsoft.OpenApi.Models.OpenApiSchema { Type = "string", Format = "date" });

    // Use C#'s nullable annotations: `string` is required and not nullable, `string?` is optional and nullable,
    // so generated clients (any language) get exact types.
    options.SupportNonNullableReferenceTypes();
    options.NonNullableReferenceTypesAsRequired();
    // ?query=&page= like the JSON bodies (binding ignores case, but generated clients copy the spec's names).
    options.DescribeAllParametersInCamelCase();

    options.AddSecurityDefinition("Bearer", new()
    {
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste your JWT token only (without the 'Bearer ' prefix).",
    });

    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
        new Microsoft.OpenApi.Models.OpenApiSecurityScheme
        {
            Reference= new Microsoft.OpenApi.Models.OpenApiReference
            {
                Type= Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                Id = "Bearer"
            }
        },
        new string []{ }
        }
    });
});
#endregion

var connectionString = builder.Configuration.GetConnectionString("Default");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Connection string 'Default' is missing or empty.");
}

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));

// Health: asks PostgreSQL "can I connect?" (Database.CanConnectAsync) on every GET /health.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<ApplicationDbContext>();

//Friendship  -  Repository and Service
builder.Services.AddScoped<IFriendshipRepository, FriendshipRepository>();
builder.Services.AddScoped<IFriendshipService, FriendshipService>();
//Upcoming birthdays - scoped like the repository it reads; the clock is shared (tests pass a fixed one)
builder.Services.AddScoped<IBirthdayService, BirthdayService>();
builder.Services.AddSingleton(TimeProvider.System);

//WishItem - Repository and Service
builder.Services.AddScoped<IWishItemRepository, WishItemRepository>();
builder.Services.AddScoped<IWishItemService, WishItemService>();

//Auth - token creation has no per-request state; AuthService uses the scoped UserManager
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
//Profile - scoped, it uses the scoped UserManager
builder.Services.AddScoped<IProfileService, ProfileService>();
//User search - scoped, it uses the per-request DbContext and UserManager
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUserSearchService, UserSearchService>();
//Google sign-in - stateless (Google's library caches Google's public keys itself), so one shared instance
builder.Services.AddSingleton<IGoogleTokenValidator, GoogleTokenValidator>();
//Email codes - scoped, they use the per-request DbContext
builder.Services.AddScoped<IEmailVerificationCodeRepository, EmailVerificationCodeRepository>();
builder.Services.AddScoped<IVerificationCodeService, VerificationCodeService>();

//Email - stateless (one SMTP connection per email), so one shared instance
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();



// Identity Configuration
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        // One account per email, also for users not created through register (e.g. Google sign-in).
        options.User.RequireUniqueEmail = true;
        // Takes effect once login passes lockoutOnFailure: true (B-LoginHardening).
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
        // Login needs a confirmed email (register → emailed code → verify); unconfirmed users get the usual 401.
        options.SignIn.RequireConfirmedEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// AutoMapper Configs
var autoMapperLicenseKey = builder.Configuration["AutoMapper:LicenseKey"];

builder.Services.AddAutoMapper(cfg =>
{
    if (!string.IsNullOrWhiteSpace(autoMapperLicenseKey))
    {
        cfg.LicenseKey = autoMapperLicenseKey;
    }
    cfg.AddProfile<AutoMapperProfile>();
});

#region Typed Options

builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<SmtpOptions>()
    .Bind(builder.Configuration.GetSection(SmtpOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<GoogleOptions>()
    .Bind(builder.Configuration.GetSection(GoogleOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<RateLimitOptions>()
    .Bind(builder.Configuration.GetSection(RateLimitOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

#endregion

#region Rate limiting

// Public auth routes: a fixed window per client IP, shared by every route with this policy.
// (Behind a reverse proxy every request has the proxy's IP; forwarded headers come with deployment.)
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy(RateLimitOptions.AuthPolicy, httpContext =>
    {
        var limit = httpContext.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;
        return RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit.PermitLimit,
                Window = TimeSpan.FromSeconds(limit.WindowSeconds),
                QueueLimit = 0
            });
    });

    // User search: a fixed window per signed-in user (search can tell whether an email is registered).
    // Needs the user, so UseRateLimiter runs after UseAuthentication. Without a user it falls back to the IP.
    options.AddPolicy(RateLimitOptions.SearchPolicy, httpContext =>
    {
        var limit = httpContext.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;
        var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return RateLimitPartition.GetFixedWindowLimiter(
            userId is not null ? $"user:{userId}" : $"ip:{httpContext.Connection.RemoteIpAddress}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit.SearchPermitLimit,
                Window = TimeSpan.FromSeconds(limit.SearchWindowSeconds),
                QueueLimit = 0
            });
    });

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        }

        var problemDetails = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context.HttpContext,
            ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Detail = "Too many requests. Try again later." }
        });
    };
});

#endregion

#region Configure JWT Authentication

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((options, jwtOptions) =>
    {
        var jwt = jwtOptions.Value;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
        };
    });

#endregion

// Secure by default: every endpoint requires an authenticated user unless it is marked [AllowAnonymous].
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});
builder.Services.AddProblemDetails();

#region CORS

const string FrontendCorsPolicy = "Frontend";

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCorsPolicy, policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod());
});

#endregion

var app = builder.Build();

// `dotnet run --project src/BirthdayApp -- seed`: add demo data to the development database, then exit.
// Only on request: tests also run as Development and need an empty database.
if (args.Contains("seed"))
{
    if (await DemoDataSeeder.SeedAsync(app.Services))
    {
        app.Logger.LogInformation("Demo data added. Log in as {Email} with password {Password}.",
            DemoDataSeeder.AliceEmail, DemoDataSeeder.Password);
    }
    else
    {
        app.Logger.LogInformation("Demo data is already there; nothing changed.");
    }
    return;
}

// Configure the HTTP request pipeline.
// ExceptionMiddleware runs first so it catches errors from every later middleware.
app.UseMiddleware<ExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseCors(FrontendCorsPolicy);

app.UseAuthentication();

// After CORS (a 429 still carries CORS headers) and after authentication (the search limit is per user).
// Before authorization, so a rejected request never reaches a controller.
app.UseRateLimiter();

app.UseAuthorization();

// For Docker, load balancers and monitors: 200 "Healthy" or 503 "Unhealthy".
// Public, GET/HEAD only, and the body is just that one word: no error details on a public URL.
app.MapHealthChecks("/health")
    .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]))
    .AllowAnonymous();

app.MapControllers();
app.Run();

// Makes the generated Program class visible to WebApplicationFactory<Program> in the test project.
public partial class Program { }

