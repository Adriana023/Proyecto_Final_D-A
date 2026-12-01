using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaVentasInventario.Data;
using SistemaVentasInventario.Models;
using SistemaVentasInventario.ViewModels;

namespace SistemaVentasInventario.Controllers
{
    // Cualquier usuario autenticado puede consultar el inventario.
    [Authorize]
    public class InventarioController : Controller
    {
        private readonly AppDbContext _appDbContext;

        public InventarioController(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }

        private static string ObtenerAlmacen(string? almacenDefault)
        {
            return string.IsNullOrWhiteSpace(almacenDefault)
                ? "Almacén principal"
                : almacenDefault.Trim();
        }

        // Lista productos activos ordenados priorizando los de stock bajo o agotado.
        [HttpGet]
        public async Task<IActionResult> Index(string? filtro, bool soloBajoStock = false)
        {
            var texto = filtro?.Trim();
            var textoLower = texto?.ToLower();

            var productosActivos = await _appDbContext.Productos
                .Where(p => p.Activo)
                .ToListAsync();

            foreach (var producto in productosActivos)
            {
                producto.AlmacenDefault = ObtenerAlmacen(producto.AlmacenDefault);
                if (producto.StockActual < 0)
                {
                    producto.StockActual = 0;
                }
            }

            var filtrados = productosActivos.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(textoLower))
            {
                filtrados = filtrados.Where(p =>
                    (!string.IsNullOrEmpty(p.Nombre) && p.Nombre.ToLower().Contains(textoLower)) ||
                    (!string.IsNullOrEmpty(p.Codigo) && p.Codigo.ToLower().Contains(textoLower)) ||
                    p.AlmacenDefault.ToLower().Contains(textoLower));
            }

            if (soloBajoStock)
            {
                filtrados = filtrados.Where(p => p.StockActual <= p.StockMinimo);
            }

            var resultado = filtrados
                .OrderBy(p => p.StockActual > p.StockMinimo)
                .ThenBy(p => p.Nombre)
                .ToList();

            ViewBag.Filtro = texto ?? string.Empty;
            ViewBag.SoloBajoStock = soloBajoStock;
            return View(resultado);
        }

        // Solo el Administrador puede ajustar directamente el stock.
        [HttpGet]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Ajustar(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var producto = await _appDbContext.Productos.FindAsync(id);
            if (producto == null)
            {
                return NotFound();
            }

            var modelo = new InventarioAjusteVM
            {
                ProductoId = producto.Id,
                Codigo = producto.Codigo,
                NombreProducto = producto.Nombre,
                Almacen = ObtenerAlmacen(producto.AlmacenDefault),
                StockActual = producto.StockActual < 0 ? 0 : producto.StockActual,
                StockMinimo = producto.StockMinimo < 0 ? 0 : producto.StockMinimo,
                TipoMovimiento = "Entrada",
                CantidadMovimiento = 1
            };

            return View(modelo);
        }

        // Aplica entrada o salida al stock actual del producto.
        [HttpPost]
        [Authorize(Roles = "Administrador")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ajustar(InventarioAjusteVM modelo)
        {
            var producto = await _appDbContext.Productos.FindAsync(modelo.ProductoId);
            if (producto == null)
            {
                return NotFound();
            }

            if (modelo.TipoMovimiento != "Entrada" && modelo.TipoMovimiento != "Salida")
            {
                ModelState.AddModelError(nameof(modelo.TipoMovimiento), "Tipo de movimiento no válido.");
            }

            if (modelo.CantidadMovimiento <= 0)
            {
                ModelState.AddModelError(nameof(modelo.CantidadMovimiento), "La cantidad debe ser mayor a 0.");
            }

            if (modelo.TipoMovimiento == "Salida" && producto.StockActual < modelo.CantidadMovimiento)
            {
                ModelState.AddModelError(
                    nameof(modelo.CantidadMovimiento),
                    $"Stock insuficiente. Disponible: {producto.StockActual}.");
            }

            if (!ModelState.IsValid)
            {
                modelo.Codigo = producto.Codigo;
                modelo.NombreProducto = producto.Nombre;
                modelo.Almacen = ObtenerAlmacen(producto.AlmacenDefault);
                modelo.StockActual = producto.StockActual;
                modelo.StockMinimo = producto.StockMinimo;
                return View(modelo);
            }

            if (modelo.TipoMovimiento == "Entrada")
            {
                producto.StockActual += modelo.CantidadMovimiento;
            }
            else
            {
                producto.StockActual -= modelo.CantidadMovimiento;
            }

            if (producto.StockActual < 0)
            {
                producto.StockActual = 0;
            }

            await _appDbContext.SaveChangesAsync();

            TempData["Mensaje"] = $"Stock actualizado ({modelo.TipoMovimiento}: {modelo.CantidadMovimiento}) para {producto.Nombre}. Stock actual: {producto.StockActual}.";
            return RedirectToAction(nameof(Index));
        }
    }
}