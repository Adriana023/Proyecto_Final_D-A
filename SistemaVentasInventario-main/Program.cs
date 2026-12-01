using SistemaVentasInventario.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using SistemaVentasInventario.Models;
using SistemaVentasInventario.Servicio;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Configuración de licencia de QuestPDF (sujeto a elegibilidad de licencia Community)
QuestPDF.Settings.License = LicenseType.Community;

// Configuración de autenticación
builder.Services.AddAuthentication(
    CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Usuario/Login";
        options.AccessDeniedPath = "/Usuario/AccesoDenegado";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();

// Servicio de contraseñas
builder.Services.AddScoped<
    IPasswordHasher<Usuario>,
    PasswordHasher<Usuario>>();

// Servicio para generar comprobantes de venta en PDF
builder.Services.AddScoped<ComprobantePdfService>();

// Registrar Entity Framework Core y SQL Server
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("ConexionSQL")));

// Controladores y vistas
builder.Services.AddControllersWithViews();

// Construcción de la aplicación
var app = builder.Build();

// Configuración de errores
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Middlewares
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Ruta principal
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Usuario}/{action=Login}/{id?}");

// Inicialización de la base de datos
using (var scope = app.Services.CreateScope())
{
    var servicios = scope.ServiceProvider;

    var context = servicios.GetRequiredService<AppDbContext>();

    // Aplicar migraciones pendientes
    await context.Database.MigrateAsync();

    var passwordHasher = servicios
        .GetRequiredService<IPasswordHasher<Usuario>>();

    // Inicializar roles y administrador
    await InicializadorDatos.InicializarAsync(
        context,
        passwordHasher);
}

app.Run();