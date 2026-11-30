using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.Tokens;
using OnlineExaminationSystem.Server.Interfaces;
using OnlineExaminationSystemAPI.Auth;
using OnlineExaminationSystemAPI.Hubs;
using OnlineExaminationSystemAPI.Model.Auth.Dtos;
using OnlineExaminationSystemAPI.Model.Auth.user;
using OnlineExaminationSystemAPI.Security;
using OnlineExaminationSystemAPI.Services;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// ---------- 1. Bind JwtSettings from appsettings.json ----------
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));

// ---------- 2. Register repositories ----------
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

// ---------- 2. Singlr repositories and Singlr Register ----------
builder.Services.AddSignalR();
builder.Services.AddSingleton<IUserIdProvider, SubUserIdProvider>();


// ---------- 3. Register JwtService ----------
builder.Services.AddSingleton<JwtService>();


// ---------- 3. Register Smtp setting ----------
builder.Services.Configure<SmtpSettings>(
    builder.Configuration.GetSection("SmtpSettings")
);

builder.Services.AddScoped<EmailService>();
builder.Services.AddSingleton<IAuditLogService, AuditLogService>();


// ---------- 4. Controllers ----------
builder.Services.AddControllers();

// ---------- 5. JWT Bearer Authentication ----------
//var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>();

//builder.Services.AddAuthentication(options =>
//{
//    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
//    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
//})
//.AddJwtBearer(options =>
//{
//    options.TokenValidationParameters = new TokenValidationParameters
//    {
//        ValidateIssuer = true,
//        ValidIssuer = jwtSettings.Issuer,

//        ValidateAudience = true,
//        ValidAudience = jwtSettings.Audience,

//        ValidateIssuerSigningKey = true,
//        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),

//        ValidateLifetime = true,
//        ClockSkew = TimeSpan.Zero,

//        RoleClaimType = "Role"
//    };
//});

var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>();

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
 {
     options.TokenValidationParameters = new TokenValidationParameters
     {
         ValidateIssuer = true,
         ValidIssuer = jwtSettings.Issuer,
         ValidateAudience = true,
         ValidAudience = jwtSettings.Audience,
         ValidateIssuerSigningKey = true,
         IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
         ValidateLifetime = true,
         ClockSkew = TimeSpan.Zero,
         RoleClaimType = "Role"
     };

     options.Events = new JwtBearerEvents
     {
         OnChallenge = async context =>
         {
             context.HandleResponse(); // suppress default 401 behavior
             context.Response.StatusCode = StatusCodes.Status401Unauthorized;
             context.Response.ContentType = "application/json";

             var envelope = new
             {
                 success = false,
                 errorMessage = "Unauthorized: invalid or expired token",
                 navigate = "/login"
             };
             await context.Response.WriteAsJsonAsync(envelope);
         }
     };

     // this code for SignalR to get the access token from query string when connecting to the hub

     options.Events = new JwtBearerEvents
     {
         OnMessageReceived = context =>
         {
             var accessToken = context.Request.Query["access_token"];
             var path = context.HttpContext.Request.Path;

             if (!string.IsNullOrEmpty(accessToken) &&
                 path.StartsWithSegments("/hubs"))
             {
                 context.Token = accessToken;
             }
             return Task.CompletedTask;
         }
     };



 });

builder.Services.AddAuthorization();


// code for add by default authorize into all controller
//builder.Services.AddControllers(options =>
//{
//    var policy = new AuthorizationPolicyBuilder()
//        .RequireAuthenticatedUser()
//        .Build();
//    options.Filters.Add(new AuthorizeFilter(policy));
//});

// ---------- 6. CORS (for React frontend on localhost & Vercel) ----------
var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.SetIsOriginAllowed(origin =>
        {
            if (string.IsNullOrWhiteSpace(origin)) return false;
            if (origin == "http://localhost:5173" || origin == "https://localhost:5173") return true;
            if (configuredOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase)) return true;
            return Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                && uri.Scheme == Uri.UriSchemeHttps
                && uri.Host.EndsWith(".vercel.app", StringComparison.OrdinalIgnoreCase);
        })
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials();
    });
});

// ---------- 7. Swagger (optional, dev only) ----------
//builder.Services.AddEndpointsApiExplorer();
//builder.Services.AddSwaggerGen();

var app = builder.Build();

//// ---------- Middleware pipeline ----------
//if (app.Environment.IsDevelopment())
//{
//    app.UseSwagger();
//    app.UseSwaggerUI();
//}

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var feature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerPathFeature>();
        var audit = context.RequestServices.GetService<IAuditLogService>();
        if (audit != null && feature?.Error != null)
        {
            await audit.LogAsync(
                $"Unhandled Error: {feature.Path}",
                $"{feature.Error.GetType().Name}: {feature.Error.Message}",
                "Critical");
        }
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { success = false, errorMessage = "An unexpected server error occurred." });
    });
});

app.UseHttpsRedirection();

app.UseCors("AllowFrontend");

app.UseAuthentication();   // must come BEFORE UseAuthorization
app.UseAuthorization();

app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications");

app.Run();