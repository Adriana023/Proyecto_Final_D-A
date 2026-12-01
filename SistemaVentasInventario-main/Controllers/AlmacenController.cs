using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaVentasInventario.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SistemaVentasInventario.Controllers
{
    [Authorize]
    public class AlmacenController : Controller
    {
        private readonly AppDbContext _appDbContext;

        public AlmacenController(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var productos = await _appDbContext.Productos
                .Where(p => p.Activo)
                .ToListAsync();

            var resumenAlmacenes = productos
                .GroupBy(p => string.IsNullOrWhiteSpace(p.AlmacenDefault)
                    ? "Almacén Principal"
                    : p.AlmacenDefault.Trim())
                .Select(g => new AlmacenResumenItem
                {
                    NombreAlmacen = g.Key,
                    CantidadProductos = g.Count(),
                    UnidadesTotales = g.Sum(p => p.StockActual),
                    ProductosStockBajo = g.Count(p => p.StockActual <= p.StockMinimo)
                })
                .OrderBy(a => a.NombreAlmacen)
                .ToList();

            return View(resumenAlmacenes);
        }
    }

    public class AlmacenResumenItem
    {
        public string NombreAlmacen { get; set; } = string.Empty;
        public int CantidadProductos { get; set; }
        public int UnidadesTotales { get; set; }
        public int ProductosStockBajo { get; set; }
    }
}