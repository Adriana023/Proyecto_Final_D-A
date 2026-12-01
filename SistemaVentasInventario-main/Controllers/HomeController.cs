using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaVentasInventario.Data;
using SistemaVentasInventario.Models;
using SistemaVentasInventario.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SistemaVentasInventario.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly AppDbContext _appDbContext;

        public HomeController(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            DateTime inicioHoy = DateTime.Today;
            DateTime inicioManana = inicioHoy.AddDays(1);

            var ventasHoy = _appDbContext.Ventas
                .Where(v => v.Fecha >= inicioHoy &&
                            v.Fecha < inicioManana);

            InicioVM modelo = new InicioVM()
            {
                ProductosActivos = await _appDbContext.Productos
                    .CountAsync(p => p.Activo),

                VentasHoyCantidad = await ventasHoy.CountAsync(),

                VentasHoyTotal = await ventasHoy
                    .SumAsync(v => (decimal?)v.Total) ?? 0,

                PedidosPendientes = await _appDbContext.Pedidos
                    .CountAsync(p => p.Estado == "Pendiente"),

                ProductosStockBajoCantidad =
                    await _appDbContext.Productos.CountAsync(
                        p => p.Activo &&
                             p.StockActual <= p.StockMinimo),

                VentasRecientes = await _appDbContext.Ventas
                    .Include(v => v.Cliente)
                    .OrderByDescending(v => v.Fecha)
                    .Take(10)
                    .ToListAsync(),

                ProductosStockBajo = await _appDbContext.Productos
                    .Where(p => p.Activo &&
                                p.StockActual <= p.StockMinimo)
                    .OrderBy(p => p.StockActual)
                    .Take(10)
                    .ToListAsync()
            };

            return View(modelo);
        }

        [HttpGet]
        public IActionResult Privacy()
        {
            return View();
        }

        [AllowAnonymous]
        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public IActionResult Error()
        {
            return View(
                new ErrorViewModel
                {
                    RequestId = Activity.Current?.Id
                        ?? HttpContext.TraceIdentifier
                });
        }
    }
}