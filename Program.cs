using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Mvc;
using UserListApp.Models;
using UserListApp.Services;

DotNetEnv.Env.NoClobber().Load();
var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders()
    .AddSimpleConsole(options => options.SingleLine = true)
    .AddFilter("Microsoft.AspNetCore", LogLevel.Warning);

if (int.TryParse(builder.Configuration["PORT"], out var port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var database = Database.Connect(builder.Configuration);
builder.Services.AddSingleton(_ => database);
builder.Services.AddSingleton<Users>();
builder.Services.AddSingleton<ConfirmationMail>();
builder.Services.AddDataProtection().SetApplicationName("UserListApp");
builder.Services.Configure<KeyManagementOptions>(options => options.XmlRepository = new DatabaseKeys(database));
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/login";
    options.Cookie.Name = "UserListApp.Auth";
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.Events.OnValidatePrincipal = async context =>
    {
        if (!long.TryParse(context.Principal?.Identity?.Name, out var id) || !await context.HttpContext.RequestServices.GetRequiredService<Users>().HasAccess(id))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
            context.HttpContext.Items["revoked"] = true;
        }
    };
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.Redirect(context.HttpContext.Items.ContainsKey("revoked") ? "/login?status=revoked" : "/login");

        return Task.CompletedTask;
    };
});

var app = builder.Build();
var defaultPassword = app.Configuration["DEFAULT_USER_PASSWORD"] ?? (app.Environment.IsDevelopment() ? "1" : null);

await Database.Initialize(database, defaultPassword);

app.UseExceptionHandler(error => error.Run(async context =>
{
    context.Response.StatusCode = 500;
    await context.Response.WriteAsync("User List App couldn't complete this request. Please try again.");
}));
app.UseStaticFiles();
app.UseRouting();
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";
    await next();
});
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
