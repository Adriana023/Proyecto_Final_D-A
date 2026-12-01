using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaVentasInventario.Data;
using SistemaVentasInventario.Models;
using SistemaVentasInventario.Servicio;

namespace SistemaVentasInventario.Controllers
{
    [Authorize(Roles = "Administrador,Vendedor")]
    public class ComprobantesController : Controller
    {
        private readonly AppDbContext _appDbContext;
        private readonly ComprobantePdfService _comprobantePdfService;

        public ComprobantesController(
            AppDbContext appDbContext,
            ComprobantePdfService comprobantePdfService)
        {
            _appDbContext = appDbContext;
            _comprobantePdfService = comprobantePdfService;
        }

        // Mostrar los documentos internos
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var comprobantes = await _appDbContext.Comprobantes
                .Include(c => c.Venta)
                    .ThenInclude(v => v.Cliente)
                .OrderByDescending(c => c.FechaEmision)
                .ToListAsync();

            return View(comprobantes);
        }

        // Cargar los datos de la venta para generar el documento
        [HttpGet]
        public async Task<IActionResult> Crear(int? ventaId)
        {
            if (ventaId == null)
            {
                return NotFound();
            }

            var venta = await _appDbContext.Ventas
                .Include(v => v.Cliente)
                .Include(v => v.Detalles)
                    .ThenInclude(d => d.Producto)
                .Include(v => v.Comprobante)
                .FirstOrDefaultAsync(v => v.Id == ventaId);

            if (venta == null)
            {
                return NotFound();
            }

            if (venta.Comprobante != null)
            {
                return RedirectToAction(
                    nameof(Detalle),
                    new { id = venta.Comprobante.Id });
            }

            return View(venta);
        }

        // Guardar el documento interno
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(
            int ventaId,
            string tipo,
            string? observaciones)
        {
            if (tipo != "Boleta interna" && tipo != "Factura interna")
            {
                TempData["Error"] = "Selecciona un tipo de documento válido.";
                return RedirectToAction("Detalle", "Ventas", new { id = ventaId });
            }

            var venta = await _appDbContext.Ventas
                .Include(v => v.Comprobante)
                .FirstOrDefaultAsync(v => v.Id == ventaId);

            if (venta == null)
            {
                return NotFound();
            }

            if (venta.Comprobante != null)
            {
                TempData["Error"] = "Esta venta ya tiene un documento interno.";
                return RedirectToAction(
                    nameof(Detalle),
                    new { id = venta.Comprobante.Id });
            }

            DateTime fecha = DateTime.Now;
            string prefijo = tipo == "Boleta interna" ? "BI" : "FI";

            Comprobante comprobante = new Comprobante()
            {
                Tipo = tipo,
                Numero = $"{prefijo}-{fecha:yyyy}-{venta.Id:000000}",
                FechaEmision = fecha,
                VentaId = venta.Id,
                Subtotal = venta.Subtotal,
                Descuento = venta.Descuento,
                Total = venta.Total,
                Observaciones = string.IsNullOrWhiteSpace(observaciones)
                    ? null
                    : observaciones.Trim()
            };

            _appDbContext.Comprobantes.Add(comprobante);

            try
            {
                await _appDbContext.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                TempData["Error"] =
                    "No se pudo guardar el documento. Verifica si ya existe para esta venta.";

                return RedirectToAction("Detalle", "Ventas", new { id = ventaId });
            }

            TempData["Mensaje"] =
                "Documento interno creado. No es un comprobante electrónico de SUNAT.";

            return RedirectToAction(nameof(Detalle), new { id = comprobante.Id });
        }

        // Mostrar el documento interno
        [HttpGet]
        public async Task<IActionResult> Detalle(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var comprobante = await _appDbContext.Comprobantes
                .Include(c => c.Venta)
                    .ThenInclude(v => v.Cliente)
                .Include(c => c.Venta)
                    .ThenInclude(v => v.Usuario)
                .Include(c => c.Venta)
                    .ThenInclude(v => v.Detalles)
                        .ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (comprobante == null)
            {
                return NotFound();
            }

            return View(comprobante);
        }

        // Descargar comprobante en formato PDF
        [HttpGet]
        public async Task<IActionResult> DescargarPdf(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var comprobante = await _appDbContext.Comprobantes
                .Include(c => c.Venta)
                    .ThenInclude(v => v.Cliente)
                .Include(c => c.Venta)
                    .ThenInclude(v => v.Usuario)
                .Include(c => c.Venta)
                    .ThenInclude(v => v.Detalles)
                        .ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (comprobante == null)
            {
                return NotFound();
            }

            byte[] pdfBytes = _comprobantePdfService.GenerarComprobantePdf(comprobante);
            string nombreArchivo = $"Comprobante-{comprobante.Numero}.pdf";

            return File(pdfBytes, "application/pdf", nombreArchivo);
        }

        // Abrir formato imprimible
        [HttpGet]
        public async Task<IActionResult> Imprimir(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var comprobante = await _appDbContext.Comprobantes
                .Include(c => c.Venta)
                    .ThenInclude(v => v.Cliente)
                .Include(c => c.Venta)
                    .ThenInclude(v => v.Usuario)
                .Include(c => c.Venta)
                    .ThenInclude(v => v.Detalles)
                        .ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (comprobante == null)
            {
                return NotFound();
            }

            return View(comprobante);
        }
    }
}