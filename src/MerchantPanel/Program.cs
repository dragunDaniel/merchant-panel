using MerchantPanel.Accounts;
using MerchantPanel.Components;
using MerchantPanel.Payments;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = Required("ConnectionStrings:Panel");
var paymentsApiUrl = Required("PaymentsApiUrl");
var signingKey = PaymentsClient.SigningKey(Required("PanelJwtKey"));
var adminPassword = Required("AdminPassword");
var operatorPassword = Required("OperatorPassword");

builder.Services.AddRazorComponents();
builder.Services.AddCascadingAuthenticationState();

builder.Services.AddDbContext<PanelDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.AddAuthorization();
builder.Services.AddIdentityCore<IdentityUser>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<PanelDbContext>()
    .AddSignInManager();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/login";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
});
builder.Services.AddScoped<StaffAccounts>();

builder.Services.AddSingleton(signingKey);
builder.Services.AddHttpClient<PaymentsClient>(client =>
{
    client.BaseAddress = new Uri($"{paymentsApiUrl.TrimEnd('/')}/");
    client.Timeout = TimeSpan.FromSeconds(15);
});

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/status/500", createScopeForErrors: true);
}

app.UseStatusCodePagesWithReExecute("/status/{0}", createScopeForStatusCodePages: true);
app.MapStaticAssets();
app.MapRazorComponents<App>();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<PanelDbContext>().Database.MigrateAsync();
    var accounts = scope.ServiceProvider.GetRequiredService<StaffAccounts>();
    await accounts.EnsureAsync("admin", Roles.Admin, adminPassword);
    await accounts.EnsureAsync("operator", Roles.Operator, operatorPassword);
}

app.Run();

string Required(string key) =>
    builder.Configuration[key] is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"Missing configuration value '{key}'.");
