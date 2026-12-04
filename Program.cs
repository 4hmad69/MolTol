using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MolTol.Data;
using MolTol.Interfaces;
using MolTol.Models;
using MolTol.Repositories;
using MolTol.Hubs;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("ApplicationDbContext")
    ?? throw new InvalidOperationException("Connection string 'ApplicationDbContext' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services
    .AddDefaultIdentity<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.User.AllowedUserNameCharacters =
            "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddScoped<
    IUserClaimsPrincipalFactory<ApplicationUser>,
    FullNameClaimsPrincipalFactory>();
builder.Services.AddSingleton<SqlConnectionFactory>();

builder.Services.AddScoped<IRepository<Category>>(serviceProvider =>
    new Repository<Category>(
        serviceProvider.GetRequiredService<SqlConnectionFactory>(),
        "Categories",
        "CategoryId"));

builder.Services.AddScoped<IRepository<Area>>(serviceProvider =>
    new Repository<Area>(
        serviceProvider.GetRequiredService<SqlConnectionFactory>(),
        "Areas",
        "AreaId"));

builder.Services.AddScoped<IRepository<Product>>(serviceProvider =>
    new Repository<Product>(
        serviceProvider.GetRequiredService<SqlConnectionFactory>(),
        "Products",
        "ProductId"));

builder.Services.AddScoped<IRepository<Shop>>(serviceProvider =>
    new Repository<Shop>(
        serviceProvider.GetRequiredService<SqlConnectionFactory>(),
        "Shops",
        "ShopId"));

builder.Services.AddScoped<IRepository<PriceReport>>(serviceProvider =>
    new Repository<PriceReport>(
        serviceProvider.GetRequiredService<SqlConnectionFactory>(),
        "PriceReports",
        "ReportId"));

builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<IAreaRepository, AreaRepository>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IShopRepository, ShopRepository>();
builder.Services.AddScoped<IPriceReportRepository, PriceReportRepository>();

builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddMemoryCache();
builder.Services.AddSignalR();
builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

var app = builder.Build();

await IdentitySeed.SeedRolesAsync(app.Services);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapRazorPages();

app.MapHub<NotificationHub>("/notificationHub");
app.Run();