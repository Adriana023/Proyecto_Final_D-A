using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaVentasInventario.Data;
using SistemaVentasInventario.Models;
using SistemaVentasInventario.ViewModels;

namespace SistemaVentasInventario.Controllers
{
    [Authorize(Roles = "Administrador")]
    public class ReportesController : Controller
    {
        private readonly AppDbContext _appDbContext;

        public ReportesController(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }

        // Consultar los reportes
        [HttpGet]
        public async Task<IActionResult> Index(DateTime? desde, DateTime? hasta)
        {
            if (desde.HasValue && hasta.HasValue &&
                hasta.Value.Date < desde.Value.Date)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "La fecha Hasta debe ser igual o posterior a Desde.");

                hasta = null;
            }

            var ventasQuery = VentasPorFecha(desde, hasta);

            ReporteVM modelo = new ReporteVM()
            {
                Desde = desde,
                Hasta = hasta,

                CantidadVentas = await ventasQuery.CountAsync(),

                TotalVentas = await ventasQuery
                    .SumAsync(v => (decimal?)v.Total) ?? 0,

                Ventas = await ventasQuery
                    .Include(v => v.Cliente)
                    .OrderByDescending(v => v.Fecha)
                    .Take(100)
                    .ToListAsync(),

                PedidosPendientes = await _appDbContext.Pedidos
                    .CountAsync(p => p.Estado == "Pendiente"),

                Pedidos = await _appDbContext.Pedidos
                    .Include(p => p.Cliente)
                    .OrderByDescending(p => p.Fecha)
                    .Take(20)
                    .ToListAsync(),

                ProductosConStockBajo = await _appDbContext.Productos
                    .CountAsync(p => p.Activo &&
                                     p.StockActual <= p.StockMinimo),

                StockBajo = await _appDbContext.Productos
                    .Where(p => p.Activo &&
                                p.StockActual <= p.StockMinimo)
                    .OrderBy(p => p.StockActual)
                    .ThenBy(p => p.Nombre)
                    .ToListAsync()
            };

            return View(modelo);
        }

        // Exportar ventas filtradas a CSV
        [HttpGet]
        public async Task<IActionResult> ExportarVentas(
            DateTime? desde,
            DateTime? hasta)
        {
            if (desde.HasValue && hasta.HasValue &&
                hasta.Value.Date < desde.Value.Date)
            {
                TempData["Error"] =
                    "La fecha Hasta debe ser igual o posterior a Desde.";

                return RedirectToAction(nameof(Index));
            }

            var ventas = await VentasPorFecha(desde, hasta)
                .Include(v => v.Cliente)
                .Include(v => v.Usuario)
                .OrderBy(v => v.Fecha)
                .ToListAsync();

            StringBuilder csv = new StringBuilder();

            csv.AppendLine(
                "Número de venta;Fecha;Cliente;Documento;Vendedor;Subtotal;Descuento;Total");

            foreach (var venta in ventas)
            {
                string[] datos =
                {
                    ProtegerCSV(venta.NumeroVenta),
                    ProtegerCSV(venta.Fecha.ToString(
                        "yyyy-MM-dd HH:mm",
                        CultureInfo.InvariantCulture)),
                    ProtegerCSV(
                        $"{venta.Cliente.Apellidos}, {venta.Cliente.Nombres}"),
                    ProtegerCSV(FormatearDocumento(venta.Cliente)),
                    ProtegerCSV(venta.Usuario.NombreUsuario),
                    ProtegerCSV(venta.Subtotal.ToString(
                        "0.00", CultureInfo.InvariantCulture)),
                    ProtegerCSV(venta.Descuento.ToString(
                        "0.00", CultureInfo.InvariantCulture)),
                    ProtegerCSV(venta.Total.ToString(
                        "0.00", CultureInfo.InvariantCulture))
                };

                csv.AppendLine(string.Join(";", datos));
            }

            return ArchivoCSV(csv.ToString(), "ventas");
        }

        // Exportar pedidos a CSV
        [HttpGet]
        public async Task<IActionResult> ExportarPedidos()
        {
            var pedidos = await _appDbContext.Pedidos
                .Include(p => p.Cliente)
                .OrderByDescending(p => p.Fecha)
                .ToListAsync();

            StringBuilder csv = new StringBuilder();

            csv.AppendLine(
                "Número de pedido;Fecha;Cliente;Documento;Entrega estimada;Estado;Adelanto;Total");

            foreach (var pedido in pedidos)
            {
                string[] datos =
                {
                    ProtegerCSV(pedido.NumeroPedido),
                    ProtegerCSV(pedido.Fecha.ToString(
                        "yyyy-MM-dd HH:mm",
                        CultureInfo.InvariantCulture)),
                    ProtegerCSV(
                        $"{pedido.Cliente.Apellidos}, {pedido.Cliente.Nombres}"),
                    ProtegerCSV(FormatearDocumento(pedido.Cliente)),
                    ProtegerCSV(pedido.FechaEntrega?.ToString(
                        "yyyy-MM-dd",
                        CultureInfo.InvariantCulture)),
                    ProtegerCSV(pedido.Estado),
                    ProtegerCSV(pedido.Adelanto.ToString(
                        "0.00", CultureInfo.InvariantCulture)),
                    ProtegerCSV(pedido.Total.ToString(
                        "0.00", CultureInfo.InvariantCulture))
                };

                csv.AppendLine(string.Join(";", datos));
            }

            return ArchivoCSV(csv.ToString(), "pedidos");
        }

        // Exportar inventario a CSV
        [HttpGet]
        public async Task<IActionResult> ExportarInventario()
        {
            var productos = await _appDbContext.Productos
                .Where(p => p.Activo)
                .OrderBy(p => p.Nombre)
                .ToListAsync();

            StringBuilder csv = new StringBuilder();

            csv.AppendLine(
                "Código;Producto;Categoría;Unidad;Stock actual;Stock mínimo;Precio de venta");

            foreach (var producto in productos)
            {
                string[] datos =
                {
                    ProtegerCSV(producto.Codigo),
                    ProtegerCSV(producto.Nombre),
                    ProtegerCSV(producto.Categoria),
                    ProtegerCSV(producto.UnidadMedida),
                    ProtegerCSV(producto.StockActual.ToString(
                        CultureInfo.InvariantCulture)),
                    ProtegerCSV(producto.StockMinimo.ToString(
                        CultureInfo.InvariantCulture)),
                    ProtegerCSV(producto.PrecioVenta.ToString(
                        "0.00", CultureInfo.InvariantCulture))
                };

                csv.AppendLine(string.Join(";", datos));
            }

            return ArchivoCSV(csv.ToString(), "inventario");
        }

        private static string FormatearDocumento(Cliente? cliente)
        {
            if (cliente == null || string.IsNullOrWhiteSpace(cliente.NumeroDocumento))
            {
                return string.Empty;
            }

            return string.IsNullOrWhiteSpace(cliente.TipoDocumento)
                ? cliente.NumeroDocumento
                : $"{cliente.TipoDocumento}: {cliente.NumeroDocumento}";
        }

        private IQueryable<Venta> VentasPorFecha(
            DateTime? desde,
            DateTime? hasta)
        {
            var consulta = _appDbContext.Ventas
                .AsNoTracking()
                .AsQueryable();

            if (desde.HasValue)
            {
                consulta = consulta.Where(
                    v => v.Fecha >= desde.Value.Date);
            }

            if (hasta.HasValue)
            {
                consulta = consulta.Where(
                    v => v.Fecha < hasta.Value.Date.AddDays(1));
            }

            return consulta;
        }

        private static string ProtegerCSV(string? valor)
        {
            string texto = valor ?? string.Empty;

            if (texto.Length > 0 &&
                "=+-@\t\r".Contains(texto[0]))
            {
                texto = "'" + texto;
            }

            return "\"" + texto.Replace("\"", "\"\"") + "\"";
        }

        private IActionResult ArchivoCSV(string contenido, string nombre)
        {
            byte[] bytes = Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(contenido))
                .ToArray();

            string fecha = DateTime.Now.ToString("yyyyMMdd-HHmm");

            return File(
                bytes,
                "text/csv; charset=utf-8",
                $"{nombre}-{fecha}.csv");
        }
    }
}