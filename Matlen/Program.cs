using System.Security.Claims;
using Matlen.Models;
using Matlen.Options;
using Matlen.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<StorageOptions>(options =>
{
    var configuredDataPath = builder.Configuration["Storage:DataPath"];
    var configuredTemplatePath = builder.Configuration["Storage:TemplatePath"];
    options.DataPath = Path.GetFullPath(configuredDataPath ?? Path.Combine(builder.Environment.ContentRootPath, "..", "data"));
    options.TemplatePath = Path.GetFullPath(configuredTemplatePath ?? Path.Combine(builder.Environment.ContentRootPath, "..", "template"));
    options.DatabasePath = Path.Combine(options.DataPath, "matlen.db");
});

builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/");
    options.Conventions.AllowAnonymousToPage("/Setup");
    options.Conventions.AllowAnonymousToPage("/Account/Login");
    options.Conventions.AllowAnonymousToPage("/Error");
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/Login";
        options.Cookie.Name = "matlen.auth";
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireClaim(ClaimTypes.Role, AppRoles.Admin));
});

builder.Services.AddHttpClient();
builder.Services.AddDbContext<MatlenDbContext>((serviceProvider, options) =>
{
    var storageOptions = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<StorageOptions>>().Value;
    options.UseSqlite($"Data Source={storageOptions.DatabasePath}");
});
builder.Services.AddScoped<DatabaseBootstrapService>();
builder.Services.AddScoped<DataSnapshotService>();
builder.Services.AddScoped<IPasswordService, PasswordService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IDictionaryImportService, DictionaryImportService>();
builder.Services.AddScoped<ITrainingService, TrainingService>();
builder.Services.AddScoped<ISetupService, SetupService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var bootstrapService = scope.ServiceProvider.GetRequiredService<DatabaseBootstrapService>();
    var snapshotService = scope.ServiceProvider.GetRequiredService<DataSnapshotService>();
    var importService = scope.ServiceProvider.GetRequiredService<IDictionaryImportService>();
    await bootstrapService.InitializeAsync();
    await importService.EnsureTemplatesImportedAsync();
    await snapshotService.SyncGlobalConfigAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    var setupService = context.RequestServices.GetRequiredService<ISetupService>();
    var needsSetup = await setupService.NeedsSetupAsync();
    var path = context.Request.Path.Value ?? string.Empty;
    var isSetupPath = path.StartsWith("/Setup", StringComparison.OrdinalIgnoreCase);
    var isLoginPath = path.StartsWith("/Account/Login", StringComparison.OrdinalIgnoreCase);
    var isStaticAsset = path.StartsWith("/css", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/js", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/lib", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/favicon", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".css", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".js", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase);

    if (needsSetup && !(isSetupPath || isStaticAsset))
    {
        context.Response.Redirect("/Setup");
        return;
    }

    if (!needsSetup && context.User.Identity?.IsAuthenticated != true && !isLoginPath && !isStaticAsset)
    {
        context.Response.Redirect("/Account/Login");
        return;
    }

    await next();
});

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();

app.Run();
