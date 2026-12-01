using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaVentasInventario.Data;
using SistemaVentasInventario.Models;
using SistemaVentasInventario.ViewModels;

namespace SistemaVentasInventario.Controllers
{
    [Authorize(Roles = "Administrador,Vendedor")]
    public class VentasController : Controller
    {
        private readonly AppDbContext _appDbContext;

        public VentasController(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }

        // Mostrar las ventas registradas
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var ventas = await _appDbContext.Ventas
                .Include(v => v.Cliente)
                .Include(v => v.Usuario)
                .OrderByDescending(v => v.Fecha)
                .ToListAsync();

            return View(ventas);
        }

        // Cargar el formulario para registrar una venta
        [HttpGet]
        public async Task<IActionResult> Crear()
        {
            await CargarDatosAsync();
            return View(new VentaVM());
        }

        // Validar y guardar la venta
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(VentaVM modelo)
        {
            var lineas = modelo.Detalles
                .Where(d => d.ProductoId > 0)
                .ToList();

            if (lineas.Count == 0)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Agrega al menos un producto a la venta.");
            }

            foreach (var linea in lineas)
            {
                if (linea.Cantidad < 1)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "La cantidad de cada producto debe ser mayor que cero.");
                }
            }

            var cliente = await _appDbContext.Clientes
                .FirstOrDefaultAsync(c => c.Id == modelo.ClienteId && c.Activo);

            if (cliente == null)
            {
                ModelState.AddModelError(
                    nameof(modelo.ClienteId),
                    "Selecciona un cliente activo.");
            }

            var idsProductos = lineas
                .Select(d => d.ProductoId)
                .Distinct()
                .ToList();

            var productos = await _appDbContext.Productos
                .Where(p => idsProductos.Contains(p.Id) && p.Activo)
                .ToListAsync();

            if (productos.Count != idsProductos.Count)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Uno o más productos no existen o están inactivos.");
            }

            foreach (var grupo in lineas.GroupBy(d => d.ProductoId))
            {
                var producto = productos.FirstOrDefault(p => p.Id == grupo.Key);

                if (producto != null &&
                    producto.StockActual < grupo.Sum(d => d.Cantidad))
                {
                    ModelState.AddModelError(
                        string.Empty,
                        $"No hay stock suficiente de {producto.Nombre}.");
                }
            }

            if (!ModelState.IsValid)
            {
                await CargarDatosAsync();
                return View(modelo);
            }

            DateTime fechaVenta = DateTime.Now;

            int usuarioId = int.Parse(
                User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            Venta venta = new Venta()
            {
                NumeroVenta = $"V-{fechaVenta:yyyyMMddHHmmssfff}",
                Fecha = fechaVenta,
                ClienteId = cliente!.Id,
                UsuarioId = usuarioId,
                Subtotal = 0,
                Descuento = 0,
                Total = 0,
                Observaciones = string.IsNullOrWhiteSpace(modelo.Observaciones)
                    ? null
                    : modelo.Observaciones.Trim()
            };

            foreach (var linea in lineas)
            {
                var producto = productos.First(p => p.Id == linea.ProductoId);

                int stockAnterior = producto.StockActual;

                producto.StockActual = producto.StockActual - linea.Cantidad;

                decimal subtotal = decimal.Round(
                    producto.PrecioVenta * linea.Cantidad,
                    2);

                DetalleVenta detalle = new DetalleVenta()
                {
                    ProductoId = producto.Id,
                    Cantidad = linea.Cantidad,
                    PrecioUnitario = producto.PrecioVenta,
                    Descuento = 0,
                    Subtotal = subtotal
                };

                venta.Detalles.Add(detalle);
                venta.Subtotal = venta.Subtotal + subtotal;

                MovimientoInventario movimiento = new MovimientoInventario()
                {
                    ProductoId = producto.Id,
                    UsuarioId = usuarioId,
                    TipoMovimiento = "Salida",
                    Cantidad = linea.Cantidad,
                    StockAnterior = stockAnterior,
                    StockNuevo = producto.StockActual,
                    Fecha = fechaVenta,
                    Motivo = "Salida por venta",
                    Referencia = venta.NumeroVenta
                };

                _appDbContext.MovimientosInventario.Add(movimiento);
            }

            venta.Total = venta.Subtotal - venta.Descuento;

            _appDbContext.Ventas.Add(venta);

            await _appDbContext.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // Mostrar el detalle de una venta
        [HttpGet]
        public async Task<IActionResult> Detalle(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var venta = await _appDbContext.Ventas
                .Include(v => v.Cliente)
                .Include(v => v.Usuario)
                .Include(v => v.Comprobante)
                .Include(v => v.Detalles)
                    .ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (venta == null)
            {
                return NotFound();
            }

            return View(venta);
        }

        // Cargar clientes y productos para el formulario
        private async Task CargarDatosAsync()
        {
            ViewBag.Clientes = await _appDbContext.Clientes
                .Where(c => c.Activo)
                .OrderBy(c => c.Apellidos)
                .ThenBy(c => c.Nombres)
                .ToListAsync();

            ViewBag.Productos = await _appDbContext.Productos
                .Where(p => p.Activo && p.StockActual > 0)
                .OrderBy(p => p.Nombre)
                .ToListAsync();
        }
    }
}