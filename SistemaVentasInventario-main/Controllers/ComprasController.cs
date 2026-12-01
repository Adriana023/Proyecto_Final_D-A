using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SistemaVentasInventario.Data;
using SistemaVentasInventario.Models;

namespace SistemaVentasInventario.Controllers
{
    [Authorize]
    public class ComprasController : Controller
    {
        private readonly AppDbContext _appDbContext;
        private static readonly List<CompraRegistroItem> _historialCompras = new();
        private static readonly object _lock = new();

        public ComprasController(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }

        [HttpGet]
        public IActionResult Index()
        {
            List<CompraRegistroItem> lista;
            lock (_lock)
            {
                lista = _historialCompras
                    .OrderByDescending(c => c.Fecha)
                    .ToList();
            }

            return View(lista);
        }

        [HttpGet]
        public async Task<IActionResult> Crear(int? cantidadSolicitada = null)
        {
            if (cantidadSolicitada.HasValue && cantidadSolicitada.Value < 0)
            {
                cantidadSolicitada = null;
            }

            var vm = new NuevaCompraVM
            {
                FechaCompra = DateTime.Today,
                CantidadSolicitada = cantidadSolicitada,
                Productos = await ObtenerProductosSelectListAsync()
            };

            ViewBag.CantidadSolicitada = cantidadSolicitada;
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(NuevaCompraVM model)
        {
            model.Proveedor = (model.Proveedor ?? string.Empty).Trim();
            model.Observacion = string.IsNullOrWhiteSpace(model.Observacion) ? null : model.Observacion.Trim();

            // Reemplaza mensajes automáticos del binder por mensajes claros en español
            ReemplazarErroresBinderEnEspanol();

            var hoy = DateTime.Today;
            var fechaMinima = hoy.AddYears(-1);

            if (model.ProductoId <= 0)
            {
                ModelState.AddModelError(
                    nameof(model.ProductoId),
                    "Falta el producto: selecciona un producto válido de la lista desplegable.");
            }

            if (string.IsNullOrWhiteSpace(model.Proveedor) || model.Proveedor.Length < 2)
            {
                ModelState.AddModelError(
                    nameof(model.Proveedor),
                    "Proveedor inválido: ingresa el nombre o razón social del proveedor (mínimo 2 caracteres).");
            }
            else if (!Regex.IsMatch(model.Proveedor, @"[a-zA-ZÁÉÍÓÚáéíóúÑñ]"))
            {
                ModelState.AddModelError(
                    nameof(model.Proveedor),
                    "Proveedor inválido: el nombre del proveedor debe contener letras, no solo números o símbolos.");
            }

            if (model.Cantidad <= 0)
            {
                ModelState.AddModelError(
                    nameof(model.Cantidad),
                    "Cantidad inválida: no se aceptan números negativos ni cero. Escribe una cantidad entera mayor a 0.");
            }

            if (model.CantidadSolicitada.HasValue && model.CantidadSolicitada.Value > 0 && model.Cantidad > model.CantidadSolicitada.Value)
            {
                ModelState.AddModelError(
                    nameof(model.Cantidad),
                    $"Cantidad excedida: ingresaste {model.Cantidad}, pero la cantidad solicitada es {model.CantidadSolicitada.Value}. Reduce la cantidad a {model.CantidadSolicitada.Value} o menos.");
            }

            if (model.CostoUnitario <= 0)
            {
                ModelState.AddModelError(
                    nameof(model.CostoUnitario),
                    "Costo unitario inválido: no se aceptan valores negativos ni cero. Ingresa un monto mayor a 0.00.");
            }

            if (string.IsNullOrWhiteSpace(model.Observacion))
            {
                ModelState.AddModelError(
                    nameof(model.Observacion),
                    "Falta Guía / Factura / Nota: ingresa el número de comprobante o guía de ingreso (ej. F001-00421).");
            }

            var fechaIngresada = model.FechaCompra == default ? hoy : model.FechaCompra.Date;
            if (fechaIngresada > hoy)
            {
                ModelState.AddModelError(
                    nameof(model.FechaCompra),
                    $"Fecha futura no permitida: la fecha de compra ({fechaIngresada:dd/MM/yyyy}) no puede ser posterior a hoy ({hoy:dd/MM/yyyy}). Selecciona la fecha actual o una pasada válida.");
            }
            else if (fechaIngresada < fechaMinima)
            {
                ModelState.AddModelError(
                    nameof(model.FechaCompra),
                    $"Fecha demasiado antigua: la fecha ({fechaIngresada:dd/MM/yyyy}) es anterior al límite permitido ({fechaMinima:dd/MM/yyyy}). Corrige la fecha dentro del último año.");
            }

            Producto? producto = null;
            if (model.ProductoId > 0)
            {
                producto = await _appDbContext.Productos
                    .FirstOrDefaultAsync(p => p.Id == model.ProductoId && p.Activo);

                if (producto == null)
                {
                    ModelState.AddModelError(
                        nameof(model.ProductoId),
                        "Producto no disponible: el producto seleccionado no existe o está inactivo. Selecciona otro producto activo.");
                }
                else if (model.CostoUnitario > 0 && producto.PrecioVenta > 0 && model.CostoUnitario > producto.PrecioVenta)
                {
                    ModelState.AddModelError(
                        nameof(model.CostoUnitario),
                        $"Costo unitario elevado: el costo ingresado ({model.CostoUnitario:0.00}) supera el precio de venta actual del producto ({producto.PrecioVenta:0.00}). Verifica el monto o actualiza primero el precio de venta.");
                }
            }

            if (!ModelState.IsValid)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "No se registró la compra. Revisa los mensajes en rojo y corrige los campos indicados antes de guardar.");
                model.Productos = await ObtenerProductosSelectListAsync();
                ViewBag.CantidadSolicitada = model.CantidadSolicitada;
                return View(model);
            }

            var usuarioId = await ObtenerUsuarioIdActualAsync();
            if (usuarioId == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Sesión sin usuario válido: no se pudo identificar al usuario autenticado para registrar el movimiento. Cierra sesión, vuelve a ingresar e inténtalo de nuevo.");
                model.Productos = await ObtenerProductosSelectListAsync();
                ViewBag.CantidadSolicitada = model.CantidadSolicitada;
                return View(model);
            }

            int stockAnterior = producto!.StockActual;
            int stockNuevo;
            try
            {
                checked
                {
                    stockNuevo = stockAnterior + model.Cantidad;
                }
            }
            catch (OverflowException)
            {
                ModelState.AddModelError(
                    nameof(model.Cantidad),
                    $"Cantidad demasiado grande: sumar {model.Cantidad} al stock actual ({stockAnterior}) excede el límite permitido. Ingresa una cantidad menor.");
                model.Productos = await ObtenerProductosSelectListAsync();
                ViewBag.CantidadSolicitada = model.CantidadSolicitada;
                return View(model);
            }

            var fechaRegistro = fechaIngresada.Add(DateTime.Now.TimeOfDay);
            if (fechaRegistro > DateTime.Now)
            {
                fechaRegistro = DateTime.Now;
            }

            await using var tx = await _appDbContext.Database.BeginTransactionAsync();

            try
            {
                producto.StockActual = stockNuevo;
                producto.PrecioCompra = model.CostoUnitario;
                producto.Proveedor = model.Proveedor;
                producto.FechaUltimaCompra = fechaRegistro;

                var referenciaDetalle = $"{model.Observacion} | Fecha compra: {fechaIngresada:dd/MM/yyyy}";

                var movimiento = new MovimientoInventario
                {
                    ProductoId = producto.Id,
                    UsuarioId = usuarioId.Value,
                    TipoMovimiento = "Entrada",
                    Cantidad = model.Cantidad,
                    StockAnterior = stockAnterior,
                    StockNuevo = stockNuevo,
                    Fecha = fechaRegistro,
                    Motivo = $"Compra a {model.Proveedor}",
                    Referencia = referenciaDetalle.Length > 100 ? referenciaDetalle[..100] : referenciaDetalle
                };

                _appDbContext.MovimientosInventario.Add(movimiento);
                await _appDbContext.SaveChangesAsync();
                await tx.CommitAsync();

                var registro = new CompraRegistroItem
                {
                    Fecha = fechaRegistro,
                    Proveedor = model.Proveedor,
                    CodigoProducto = producto.Codigo,
                    NombreProducto = producto.Nombre,
                    Cantidad = model.Cantidad,
                    CostoUnitario = model.CostoUnitario,
                    Total = model.Cantidad * model.CostoUnitario,
                    Observacion = model.Observacion
                };

                lock (_lock)
                {
                    _historialCompras.Add(registro);
                }

                TempData["MensajeExito"] = $"Compra registrada correctamente. Stock de '{producto.Nombre}' actualizado de {stockAnterior} a {stockNuevo}.";
                TempData["Success"] = TempData["MensajeExito"];
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                await tx.RollbackAsync();
                var detalle = ex.InnerException?.Message ?? ex.Message;
                ModelState.AddModelError(
                    string.Empty,
                    $"Error al guardar en la base de datos ({detalle}). No se modificó el stock; revisa los datos e inténtalo de nuevo.");
                model.Productos = await ObtenerProductosSelectListAsync();
                ViewBag.CantidadSolicitada = model.CantidadSolicitada;
                return View(model);
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                ModelState.AddModelError(
                    string.Empty,
                    $"Ocurrió un error inesperado al registrar la compra ({ex.Message}). No se aplicaron cambios al inventario; inténtalo nuevamente.");
                model.Productos = await ObtenerProductosSelectListAsync();
                ViewBag.CantidadSolicitada = model.CantidadSolicitada;
                return View(model);
            }
        }

        private void ReemplazarErroresBinderEnEspanol()
        {
            foreach (var entry in ModelState)
            {
                if (entry.Value == null || entry.Value.Errors.Count == 0)
                {
                    continue;
                }

                bool tieneErrorTecnico = entry.Value.Errors.Any(err =>
                    err.ErrorMessage.Contains("not valid", StringComparison.OrdinalIgnoreCase) ||
                    err.ErrorMessage.Contains("must be a date", StringComparison.OrdinalIgnoreCase) ||
                    err.ErrorMessage.Contains("could not be converted", StringComparison.OrdinalIgnoreCase));

                if (tieneErrorTecnico)
                {
                    entry.Value.Errors.Clear();
                    entry.Value.Errors.Add(entry.Key switch
                    {
                        nameof(NuevaCompraVM.Cantidad) => "Cantidad inválida: ingresa un número entero positivo mayor a 0 (sin negativos ni decimales).",
                        nameof(NuevaCompraVM.CostoUnitario) => "Costo unitario inválido: ingresa un monto numérico positivo mayor a 0.00.",
                        nameof(NuevaCompraVM.FechaCompra) => "Fecha inválida: selecciona una fecha correcta dentro del último año y no posterior a hoy.",
                        nameof(NuevaCompraVM.ProductoId) => "Producto inválido: selecciona un producto de la lista.",
                        _ => "Valor inválido: revisa el formato ingresado en este campo."
                    });
                }
            }
        }

        private async Task<int?> ObtenerUsuarioIdActualAsync()
        {
            var claimId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(claimId, out int parsedId))
            {
                return parsedId;
            }

            var nombreUsuario = User.Identity?.Name;
            if (!string.IsNullOrWhiteSpace(nombreUsuario))
            {
                var usuario = await _appDbContext.Usuarios
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.NombreUsuario == nombreUsuario);

                return usuario?.Id;
            }

            return null;
        }

        private async Task<List<SelectListItem>> ObtenerProductosSelectListAsync()
        {
            return await _appDbContext.Productos
                .Where(p => p.Activo)
                .OrderBy(p => p.Nombre)
                .Select(p => new SelectListItem
                {
                    Value = p.Id.ToString(),
                    Text = $"{p.Codigo} - {p.Nombre} (Stock: {p.StockActual})"
                })
                .ToListAsync();
        }

        public class NuevaCompraVM
        {
            [Required(ErrorMessage = "Selecciona un producto.")]
            [Range(1, int.MaxValue, ErrorMessage = "Selecciona un producto válido.")]
            [Display(Name = "Producto")]
            public int ProductoId { get; set; }

            [Required(ErrorMessage = "Ingresa el nombre del proveedor.")]
            [StringLength(150, MinimumLength = 2, ErrorMessage = "El proveedor debe tener entre 2 y 150 caracteres.")]
            public string Proveedor { get; set; } = string.Empty;

            [Required(ErrorMessage = "Ingresa la cantidad.")]
            [Range(1, int.MaxValue, ErrorMessage = "La cantidad debe ser un número entero mayor a 0.")]
            public int Cantidad { get; set; } = 1;

            public int? CantidadSolicitada { get; set; }

            [Required(ErrorMessage = "Ingresa el costo unitario.")]
            [Range(0.01, double.MaxValue, ErrorMessage = "El costo unitario debe ser mayor a 0.00.")]
            [Display(Name = "Costo unitario")]
            public decimal CostoUnitario { get; set; }

            [Required(ErrorMessage = "Selecciona la fecha de compra.")]
            [DataType(DataType.Date)]
            [Display(Name = "Fecha de compra")]
            public DateTime FechaCompra { get; set; } = DateTime.Today;

            [Required(ErrorMessage = "Ingresa la guía, factura o nota.")]
            [StringLength(100, ErrorMessage = "La observación o documento no puede superar los 100 caracteres.")]
            [Display(Name = "Guía / Factura / Nota")]
            public string? Observacion { get; set; }

            public List<SelectListItem> Productos { get; set; } = new();
        }

        public class CompraRegistroItem
        {
            public DateTime Fecha { get; set; }
            public string Proveedor { get; set; } = string.Empty;
            public string CodigoProducto { get; set; } = string.Empty;
            public string NombreProducto { get; set; } = string.Empty;
            public int Cantidad { get; set; }
            public decimal CostoUnitario { get; set; }
            public decimal Total { get; set; }
            public string? Observacion { get; set; }
        }
    }
}