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
    public class PedidosController : Controller
    {
        private readonly AppDbContext _appDbContext;

        public PedidosController(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var pedidos = await _appDbContext.Pedidos
                .Include(p => p.Cliente)
                .Include(p => p.Usuario)
                .OrderByDescending(p => p.Fecha)
                .ToListAsync();

            return View(pedidos);
        }

        [HttpGet]
        public async Task<IActionResult> Crear()
        {
            await CargarDatosAsync();
            return View(new PedidoVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(PedidoVM modelo)
        {
            var lineas = modelo.Detalles
                .Where(d => d.ProductoId > 0)
                .ToList();

            if (lineas.Count == 0)
            {
                ModelState.AddModelError(
                    "",
                    "Agrega al menos un producto al pedido.");
            }

            if (lineas.Any(d => d.Cantidad < 1))
            {
                ModelState.AddModelError(
                    "",
                    "La cantidad debe ser mayor que cero.");
            }

            var cliente = await _appDbContext.Clientes
                .FirstOrDefaultAsync(c => c.Id == modelo.ClienteId && c.Activo);

            if (cliente == null)
            {
                ModelState.AddModelError(
                    nameof(modelo.ClienteId),
                    "Selecciona un cliente activo.");
            }

            var ids = lineas
                .Select(d => d.ProductoId)
                .Distinct()
                .ToList();

            var productos = await _appDbContext.Productos
                .Where(p => ids.Contains(p.Id) && p.Activo)
                .ToListAsync();

            if (productos.Count != ids.Count)
            {
                ModelState.AddModelError(
                    "",
                    "Uno o más productos no existen o están inactivos.");
            }

            foreach (var grupo in lineas.GroupBy(d => d.ProductoId))
            {
                var producto = productos.FirstOrDefault(p => p.Id == grupo.Key);

                if (producto != null &&
                    producto.StockActual < grupo.Sum(d => d.Cantidad))
                {
                    ModelState.AddModelError(
                        "",
                        $"Stock insuficiente para {producto.Nombre}.");
                }
            }

            decimal total = 0;

            foreach (var linea in lineas)
            {
                var producto = productos.FirstOrDefault(
                    p => p.Id == linea.ProductoId);

                if (producto != null)
                {
                    total += producto.PrecioVenta * linea.Cantidad;
                }
            }

            if (modelo.Adelanto > total)
            {
                ModelState.AddModelError(
                    nameof(modelo.Adelanto),
                    "El adelanto supera el total del pedido.");
            }

            if (!ModelState.IsValid)
            {
                await CargarDatosAsync();
                return View(modelo);
            }

            DateTime fecha = DateTime.Now;

            Pedido pedido = new Pedido()
            {
                NumeroPedido = $"PED-{fecha:yyyyMMddHHmmssfff}",
                Fecha = fecha,
                FechaEntrega = modelo.FechaEntrega,
                ClienteId = cliente!.Id,
                UsuarioId = int.Parse(
                    User.FindFirstValue(ClaimTypes.NameIdentifier)!),
                Total = decimal.Round(total, 2),
                Adelanto = modelo.Adelanto,
                Estado = "Pendiente",
                Observaciones = string.IsNullOrWhiteSpace(modelo.Observaciones)
                    ? null
                    : modelo.Observaciones.Trim()
            };

            foreach (var linea in lineas)
            {
                var producto = productos.First(
                    p => p.Id == linea.ProductoId);

                decimal subtotal = decimal.Round(
                    producto.PrecioVenta * linea.Cantidad,
                    2);

                pedido.Detalles.Add(new DetallePedido()
                {
                    ProductoId = producto.Id,
                    Cantidad = linea.Cantidad,
                    PrecioUnitario = producto.PrecioVenta,
                    Descuento = 0,
                    Subtotal = subtotal
                });
            }

            _appDbContext.Pedidos.Add(pedido);
            await _appDbContext.SaveChangesAsync();

            TempData["Mensaje"] = "Pedido registrado correctamente.";

            return RedirectToAction(nameof(Index));
        }

        // Mostrar el detalle de un pedido
        [HttpGet]
        public async Task<IActionResult> Detalle(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var pedido = await _appDbContext.Pedidos
                .Include(p => p.Cliente)
                .Include(p => p.Usuario)
                .Include(p => p.Venta)
                .Include(p => p.Detalles)
                    .ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (pedido == null)
            {
                return NotFound();
            }

            return View(pedido);
        }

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

        // Cancelar un pedido pendiente
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancelar(int id)
        {
            var pedido = await _appDbContext.Pedidos.FindAsync(id);

            if (pedido == null)
            {
                return NotFound();
            }

            if (pedido.Estado != "Pendiente")
            {
                TempData["Error"] = "Solo se pueden cancelar pedidos pendientes.";
                return RedirectToAction(nameof(Detalle), new { id });
            }

            pedido.Estado = "Cancelado";

            await _appDbContext.SaveChangesAsync();

            TempData["Mensaje"] = "Pedido cancelado.";
            return RedirectToAction(nameof(Detalle), new { id });
        }

        // Convertir un pedido pendiente en venta
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConvertirEnVenta(int id)
        {
            var pedido = await _appDbContext.Pedidos
                .Include(p => p.Detalles)
                    .ThenInclude(d => d.Producto)
                .Include(p => p.Venta)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (pedido == null)
            {
                return NotFound();
            }

            if (pedido.Estado != "Pendiente" || pedido.Venta != null)
            {
                TempData["Error"] = "Este pedido ya no está pendiente.";
                return RedirectToAction(nameof(Detalle), new { id });
            }

            // Validar stock y estado de los productos
            foreach (var grupo in pedido.Detalles.GroupBy(d => d.ProductoId))
            {
                var producto = grupo.First().Producto;
                int cantidadSolicitada = grupo.Sum(d => d.Cantidad);

                if (!producto.Activo)
                {
                    TempData["Error"] =
                        $"El producto {producto.Nombre} está inactivo.";

                    return RedirectToAction(nameof(Detalle), new { id });
                }

                if (producto.StockActual < cantidadSolicitada)
                {
                    TempData["Error"] =
                        $"Stock insuficiente para {producto.Nombre}. Disponible: {producto.StockActual}.";

                    return RedirectToAction(nameof(Detalle), new { id });
                }
            }

            DateTime fechaVenta = DateTime.Now;

            int usuarioId = int.Parse(
                User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            Venta venta = new Venta()
            {
                NumeroVenta = $"V-{fechaVenta:yyyyMMddHHmmssfff}",
                Fecha = fechaVenta,
                ClienteId = pedido.ClienteId,
                UsuarioId = usuarioId,
                PedidoId = pedido.Id,
                Observaciones = pedido.Observaciones,
                Subtotal = 0,
                Descuento = 0,
                Total = 0
            };

            // Registrar detalles y descontar stock
            foreach (var detallePedido in pedido.Detalles)
            {
                var producto = detallePedido.Producto;

                int stockAnterior = producto.StockActual;

                producto.StockActual =
                    producto.StockActual - detallePedido.Cantidad;

                venta.Detalles.Add(new DetalleVenta()
                {
                    ProductoId = producto.Id,
                    Cantidad = detallePedido.Cantidad,
                    PrecioUnitario = detallePedido.PrecioUnitario,
                    Descuento = detallePedido.Descuento,
                    Subtotal = detallePedido.Subtotal
                });

                venta.Subtotal += detallePedido.PrecioUnitario *
                                  detallePedido.Cantidad;

                // Registrar movimiento de inventario
                _appDbContext.MovimientosInventario.Add(
                    new MovimientoInventario()
                    {
                        ProductoId = producto.Id,
                        UsuarioId = usuarioId,
                        TipoMovimiento = "Salida",
                        Cantidad = detallePedido.Cantidad,
                        StockAnterior = stockAnterior,
                        StockNuevo = producto.StockActual,
                        Fecha = fechaVenta,
                        Motivo = "Salida por pedido atendido",
                        Referencia = venta.NumeroVenta
                    });
            }

            // Calcular los totales de la venta
            venta.Descuento = pedido.Detalles.Sum(d => d.Descuento);
            venta.Total = venta.Subtotal - venta.Descuento;

            // Cambiar estado del pedido
            pedido.Estado = "Atendido";

            // Guardar la venta
            _appDbContext.Ventas.Add(venta);

            await _appDbContext.SaveChangesAsync();

            TempData["Mensaje"] = "El pedido se convirtió en venta.";

            return RedirectToAction("Detalle", "Ventas", new { id = venta.Id });
        }
    }
}