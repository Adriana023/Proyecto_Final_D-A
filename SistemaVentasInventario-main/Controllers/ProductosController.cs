using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaVentasInventario.Data;
using SistemaVentasInventario.Models;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace SistemaVentasInventario.Controllers
{
    [Authorize]
    public class ProductosController : Controller
    {
        private static readonly Regex RegexCodigoProducto = new(@"^[A-Za-z0-9_-]{3,20}$", RegexOptions.Compiled);
        private static readonly Regex RegexNombreProducto = new(@"^[A-Za-zÁÉÍÓÚÜáéíóúüÑñ]{2,50}$", RegexOptions.Compiled);

        private static readonly HashSet<string> CategoriasPermitidas = new(StringComparer.OrdinalIgnoreCase)
        {
            "Tazas y mugs",
            "Vajilla",
            "Decoración",
            "Utensilios de cocina",
            "Personalizados",
            "Cerámica tradicional"
        };

        private static readonly HashSet<string> UnidadesMedidaPermitidas = new(StringComparer.OrdinalIgnoreCase)
        {
            "Kilogramo",
            "Gramo",
            "Litro",
            "Mililitro",
            "Metro",
            "Centímetro"
        };

        private readonly AppDbContext _appDbContext;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public ProductosController(
            AppDbContext appDbContext,
            IWebHostEnvironment webHostEnvironment)
        {
            _appDbContext = appDbContext;
            _webHostEnvironment = webHostEnvironment;
        }

        // Mostrar la lista de productos
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var productos = await _appDbContext.Productos
                .OrderByDescending(p => p.Id)
                .ToListAsync();
            return View(productos);
        }

        // Cargar el formulario para crear un producto
        [HttpGet]
        [Authorize(Roles = "Administrador")]
        public IActionResult Crear()
        {
            var modelo = new Producto
            {
                Moneda = "PEN",
                PorcentajeImpuesto = 18,
                AplicaImpuesto = true,
                Activo = true
            };
            return View(modelo);
        }

        // Guardar el producto en la base de datos
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Crear(Producto producto, IFormFile? imagenArchivo)
        {
            NormalizarProducto(producto);
            ValidarDatosProducto(producto, esEdicion: false);

            if (!string.IsNullOrWhiteSpace(producto.Codigo) && RegexCodigoProducto.IsMatch(producto.Codigo))
            {
                bool codigoExiste = await _appDbContext.Productos
                    .AnyAsync(p => p.Codigo.ToUpper() == producto.Codigo.ToUpper());

                if (codigoExiste)
                {
                    ModelState.AddModelError(
                        nameof(producto.Codigo),
                        $"Ya existe un producto con el código '{producto.Codigo}'. Escribe un código diferente para evitar duplicados.");
                }
            }

            if (!string.IsNullOrWhiteSpace(producto.Nombre) && RegexNombreProducto.IsMatch(producto.Nombre))
            {
                bool nombreExiste = await _appDbContext.Productos
                    .AnyAsync(p => p.Nombre.ToLower() == producto.Nombre.ToLower());

                if (nombreExiste)
                {
                    ModelState.AddModelError(
                        nameof(producto.Nombre),
                        $"Ya existe un producto llamado '{producto.Nombre}'. Usa un nombre distinto o agrega una característica (color, tamaño o modelo).");
                }
            }

            if (imagenArchivo != null && imagenArchivo.Length > 0)
            {
                var errorImagen = ValidarImagen(imagenArchivo);
                if (errorImagen != null)
                {
                    ModelState.AddModelError(nameof(producto.ImagenUrl), errorImagen);
                }
            }

            if (!ModelState.IsValid)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "No se pudo registrar el producto. Revisa los campos marcados en rojo y corrige los datos indicados.");
                return View(producto);
            }

            int? usuarioId = ObtenerUsuarioIdActual();
            if (usuarioId == null && producto.StockActual > 0)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "No se pudo identificar tu usuario en la sesión para registrar el movimiento de stock inicial. Cierra sesión, vuelve a ingresar e inténtalo de nuevo.");
                return View(producto);
            }

            string? rutaImagenGuardada = null;

            try
            {
                CalcularPrecioNeto(producto);

                if (imagenArchivo != null && imagenArchivo.Length > 0)
                {
                    rutaImagenGuardada = await GuardarImagenAsync(imagenArchivo);
                    producto.ImagenUrl = rutaImagenGuardada;
                }

                _appDbContext.Productos.Add(producto);
                await _appDbContext.SaveChangesAsync();

                // Registrar el stock inicial en el historial
                if (producto.StockActual > 0)
                {
                    var movimientoInicial = new MovimientoInventario
                    {
                        ProductoId = producto.Id,
                        UsuarioId = usuarioId!.Value,
                        TipoMovimiento = "Entrada",
                        Cantidad = producto.StockActual,
                        StockAnterior = 0,
                        StockNuevo = producto.StockActual,
                        Fecha = DateTime.Now,
                        Motivo = "Stock inicial"
                    };

                    _appDbContext.MovimientosInventario.Add(movimientoInicial);
                    await _appDbContext.SaveChangesAsync();
                }

                TempData["Success"] = $"Producto '{producto.Nombre}' ({producto.Codigo}) registrado correctamente.";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                EliminarImagenAnterior(rutaImagenGuardada);
                string detalle = ex.InnerException?.Message ?? ex.Message;

                if (detalle.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) ||
                    detalle.Contains("duplicate", StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Error de duplicado en la base de datos: el código o identificador ya existe. Cambia el código del producto e inténtalo nuevamente.");
                }
                else
                {
                    ModelState.AddModelError(
                        string.Empty,
                        $"No se pudo guardar en la base de datos ({detalle}). Verifica que todos los campos tengan el formato correcto y vuelve a intentarlo.");
                }

                return View(producto);
            }
            catch (Exception ex)
            {
                EliminarImagenAnterior(rutaImagenGuardada);
                ModelState.AddModelError(
                    string.Empty,
                    $"Ocurrió un error inesperado al registrar el producto: {ex.Message}. Revisa los datos e inténtalo de nuevo.");
                return View(producto);
            }
        }

        // Cargar el formulario para editar un producto
        [HttpGet]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Editar(int? id)
        {
            if (id == null)
            {
                TempData["Error"] = "No se especificó el producto a editar. Selecciona un producto desde la lista.";
                return RedirectToAction(nameof(Index));
            }

            var producto = await _appDbContext.Productos.FindAsync(id);

            if (producto == null)
            {
                TempData["Error"] = "El producto solicitado no existe o ya fue eliminado.";
                return RedirectToAction(nameof(Index));
            }

            return View(producto);
        }

        // Guardar los cambios del producto
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Editar(int id, Producto producto, IFormFile? imagenArchivo)
        {
            if (id != producto.Id)
            {
                TempData["Error"] = "El identificador del producto no coincide. Vuelve a abrir la edición desde el listado.";
                return RedirectToAction(nameof(Index));
            }

            var productoGuardado = await _appDbContext.Productos.FindAsync(id);

            if (productoGuardado == null)
            {
                TempData["Error"] = "El producto que intentas editar ya no existe en el sistema.";
                return RedirectToAction(nameof(Index));
            }

            NormalizarProducto(producto);
            ValidarDatosProducto(producto, esEdicion: true);

            if (!string.IsNullOrWhiteSpace(producto.Codigo) && RegexCodigoProducto.IsMatch(producto.Codigo))
            {
                bool codigoExiste = await _appDbContext.Productos
                    .AnyAsync(p => p.Codigo.ToUpper() == producto.Codigo.ToUpper() && p.Id != id);

                if (codigoExiste)
                {
                    ModelState.AddModelError(
                        nameof(producto.Codigo),
                        $"Ya existe otro producto con el código '{producto.Codigo}'. Escribe un código único para evitar duplicados.");
                }
            }

            if (!string.IsNullOrWhiteSpace(producto.Nombre) && RegexNombreProducto.IsMatch(producto.Nombre))
            {
                bool nombreExiste = await _appDbContext.Productos
                    .AnyAsync(p => p.Nombre.ToLower() == producto.Nombre.ToLower() && p.Id != id);

                if (nombreExiste)
                {
                    ModelState.AddModelError(
                        nameof(producto.Nombre),
                        $"Ya existe otro producto con el nombre '{producto.Nombre}'. Usa un nombre diferente.");
                }
            }

            if (imagenArchivo != null && imagenArchivo.Length > 0)
            {
                var errorImagen = ValidarImagen(imagenArchivo);
                if (errorImagen != null)
                {
                    ModelState.AddModelError(nameof(producto.ImagenUrl), errorImagen);
                }
            }

            if (!ModelState.IsValid)
            {
                producto.StockActual = productoGuardado.StockActual;
                producto.ImagenUrl = productoGuardado.ImagenUrl;
                ModelState.AddModelError(
                    string.Empty,
                    "No se guardaron los cambios. Revisa los campos marcados en rojo y corrige lo indicado.");
                return View(producto);
            }

            string? imagenAnterior = productoGuardado.ImagenUrl;
            string? nuevaImagen = null;

            try
            {
                CalcularPrecioNeto(producto);

                if (imagenArchivo != null && imagenArchivo.Length > 0)
                {
                    nuevaImagen = await GuardarImagenAsync(imagenArchivo);
                    productoGuardado.ImagenUrl = nuevaImagen;
                }

                productoGuardado.Codigo = producto.Codigo;
                productoGuardado.Nombre = producto.Nombre;
                productoGuardado.DescripcionCorta = producto.DescripcionCorta;
                productoGuardado.Descripcion = producto.Descripcion;
                productoGuardado.Categoria = producto.Categoria;
                productoGuardado.UnidadMedida = producto.UnidadMedida;
                productoGuardado.Moneda = producto.Moneda;
                productoGuardado.PrecioCompra = producto.PrecioCompra;
                productoGuardado.PrecioVenta = producto.PrecioVenta;
                productoGuardado.AplicaImpuesto = producto.AplicaImpuesto;
                productoGuardado.PorcentajeImpuesto = producto.PorcentajeImpuesto;
                productoGuardado.PrecioNeto = producto.PrecioNeto;
                productoGuardado.StockMinimo = producto.StockMinimo;
                productoGuardado.Marca = producto.Marca;
                productoGuardado.AlmacenDefault = producto.AlmacenDefault;
                productoGuardado.Proveedor = producto.Proveedor;
                productoGuardado.ClasificacionAbc = producto.ClasificacionAbc;
                productoGuardado.FechaUltimaCompra = producto.FechaUltimaCompra;
                productoGuardado.Activo = producto.Activo;

                await _appDbContext.SaveChangesAsync();

                if (!string.IsNullOrWhiteSpace(nuevaImagen))
                {
                    EliminarImagenAnterior(imagenAnterior);
                }

                TempData["Success"] = $"Producto '{productoGuardado.Nombre}' actualizado correctamente.";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                EliminarImagenAnterior(nuevaImagen);
                string detalle = ex.InnerException?.Message ?? ex.Message;

                ModelState.AddModelError(
                    string.Empty,
                    $"No se pudieron guardar los cambios en la base de datos ({detalle}). Verifica que no haya códigos repetidos ni valores inválidos e inténtalo de nuevo.");

                producto.StockActual = productoGuardado.StockActual;
                producto.ImagenUrl = imagenAnterior;
                return View(producto);
            }
            catch (Exception ex)
            {
                EliminarImagenAnterior(nuevaImagen);
                ModelState.AddModelError(
                    string.Empty,
                    $"Ocurrió un error inesperado al actualizar el producto: {ex.Message}. Revisa los campos e inténtalo nuevamente.");

                producto.StockActual = productoGuardado.StockActual;
                producto.ImagenUrl = imagenAnterior;
                return View(producto);
            }
        }

        // Cargar formulario para registrar un movimiento
        [HttpGet]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Movimiento(int? id)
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

            ViewBag.Producto = producto;

            return View(new MovimientoInventario());
        }

        // Guardar una entrada o salida de stock
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Movimiento(
            int id, MovimientoInventario movimiento)
        {
            var producto = await _appDbContext.Productos.FindAsync(id);

            if (producto == null)
            {
                return NotFound();
            }

            ViewBag.Producto = producto;

            if (movimiento.TipoMovimiento != "Entrada" &&
                movimiento.TipoMovimiento != "Salida")
            {
                ModelState.AddModelError(
                    nameof(movimiento.TipoMovimiento),
                    "Selecciona Entrada o Salida.");
            }

            if (movimiento.Cantidad <= 0)
            {
                ModelState.AddModelError(
                    nameof(movimiento.Cantidad),
                    "La cantidad debe ser mayor que cero. Escribe un número entero positivo.");
            }

            if (string.IsNullOrWhiteSpace(movimiento.Motivo))
            {
                ModelState.AddModelError(
                    nameof(movimiento.Motivo),
                    "Escribe el motivo del movimiento (por ejemplo: Compra, Ajuste o Devolución).");
            }

            int? usuarioId = ObtenerUsuarioIdActual();
            if (usuarioId == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "No se pudo identificar tu usuario en la sesión. Vuelve a iniciar sesión e inténtalo de nuevo.");
            }

            if (!ModelState.IsValid)
            {
                return View(movimiento);
            }

            int stockAnterior = producto.StockActual;
            int stockNuevo = movimiento.TipoMovimiento == "Entrada"
                ? stockAnterior + movimiento.Cantidad
                : stockAnterior - movimiento.Cantidad;

            if (stockNuevo < 0)
            {
                ModelState.AddModelError(
                    nameof(movimiento.Cantidad),
                    $"No puedes retirar {movimiento.Cantidad} unidades porque solo hay {stockAnterior} disponibles. Reduce la cantidad o registra una Entrada.");

                return View(movimiento);
            }

            try
            {
                producto.StockActual = stockNuevo;

                var nuevoMovimiento = new MovimientoInventario
                {
                    ProductoId = producto.Id,
                    UsuarioId = usuarioId!.Value,
                    TipoMovimiento = movimiento.TipoMovimiento,
                    Cantidad = movimiento.Cantidad,
                    StockAnterior = stockAnterior,
                    StockNuevo = stockNuevo,
                    Fecha = DateTime.Now,
                    Motivo = movimiento.Motivo!.Trim()
                };

                _appDbContext.MovimientosInventario.Add(nuevoMovimiento);
                await _appDbContext.SaveChangesAsync();

                TempData["Success"] = $"Movimiento de {movimiento.TipoMovimiento.ToLower()} registrado. Nuevo stock: {stockNuevo}.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(
                    string.Empty,
                    $"No se pudo registrar el movimiento ({ex.Message}). Verifica los datos e inténtalo nuevamente.");
                return View(movimiento);
            }
        }

        // Mostrar el historial de movimientos de un producto
        [HttpGet]
        public async Task<IActionResult> Historial(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var producto = await _appDbContext.Productos
                .Include(p => p.MovimientosInventario)
                .ThenInclude(m => m.Usuario)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (producto == null)
            {
                return NotFound();
            }

            return View(producto);
        }

        // --- Métodos auxiliares ---

        private static void NormalizarProducto(Producto producto)
        {
            producto.Codigo = (producto.Codigo ?? string.Empty).Trim().ToUpperInvariant();
            producto.Nombre = (producto.Nombre ?? string.Empty).Trim();
            producto.DescripcionCorta = string.IsNullOrWhiteSpace(producto.DescripcionCorta)
                ? null : producto.DescripcionCorta.Trim();
            producto.Descripcion = string.IsNullOrWhiteSpace(producto.Descripcion)
                ? null : producto.Descripcion.Trim();
            producto.Categoria = (producto.Categoria ?? string.Empty).Trim();
            producto.UnidadMedida = (producto.UnidadMedida ?? string.Empty).Trim();
            producto.Moneda = string.IsNullOrWhiteSpace(producto.Moneda)
                ? "PEN" : producto.Moneda.Trim().ToUpperInvariant();
            producto.Marca = string.IsNullOrWhiteSpace(producto.Marca) ? null : producto.Marca.Trim();
            producto.AlmacenDefault = string.IsNullOrWhiteSpace(producto.AlmacenDefault)
                ? null : producto.AlmacenDefault.Trim();
            producto.Proveedor = string.IsNullOrWhiteSpace(producto.Proveedor)
                ? null : producto.Proveedor.Trim();
            producto.ClasificacionAbc = string.IsNullOrWhiteSpace(producto.ClasificacionAbc)
                ? null : producto.ClasificacionAbc.Trim().ToUpperInvariant();
        }

        private void ValidarDatosProducto(Producto producto, bool esEdicion)
        {
            if (string.IsNullOrWhiteSpace(producto.Codigo))
            {
                ModelState.AddModelError(
                    nameof(producto.Codigo),
                    "El código es obligatorio. Escribe un código único (ej. CER-001).");
            }
            else if (!RegexCodigoProducto.IsMatch(producto.Codigo))
            {
                ModelState.AddModelError(
                    nameof(producto.Codigo),
                    "El código debe tener entre 3 y 20 caracteres (letras, números, - o _), sin espacios ni símbolos como +.");
            }

            if (string.IsNullOrWhiteSpace(producto.Nombre))
            {
                ModelState.AddModelError(
                    nameof(producto.Nombre),
                    "El nombre es obligatorio. Escribe el nombre del producto.");
            }
            else if (!RegexNombreProducto.IsMatch(producto.Nombre))
            {
                ModelState.AddModelError(
                    nameof(producto.Nombre),
                    "El nombre solo puede contener letras (sin +, -, números ni espacios), entre 2 y 50 caracteres.");
            }

            if (string.IsNullOrWhiteSpace(producto.Categoria))
            {
                ModelState.AddModelError(
                    nameof(producto.Categoria),
                    "Selecciona una categoría.");
            }
            else if (!CategoriasPermitidas.Contains(producto.Categoria))
            {
                ModelState.AddModelError(
                    nameof(producto.Categoria),
                    "La categoría seleccionada no es válida. Elige una opción de la lista.");
            }

            if (string.IsNullOrWhiteSpace(producto.UnidadMedida))
            {
                ModelState.AddModelError(
                    nameof(producto.UnidadMedida),
                    "Selecciona una unidad de medida.");
            }
            else if (!UnidadesMedidaPermitidas.Contains(producto.UnidadMedida))
            {
                ModelState.AddModelError(
                    nameof(producto.UnidadMedida),
                    "La unidad de medida seleccionada no es válida. Elige una opción de la lista.");
            }

            if (producto.PrecioCompra <= 0)
            {
                ModelState.AddModelError(
                    nameof(producto.PrecioCompra),
                    "El precio de compra debe ser mayor que 0. Ingresa un monto positivo.");
            }

            if (producto.PrecioVenta <= 0)
            {
                ModelState.AddModelError(
                    nameof(producto.PrecioVenta),
                    "El precio de venta debe ser mayor que 0. Ingresa un monto positivo.");
            }

            if (producto.PrecioCompra > 0 && producto.PrecioVenta > 0 && producto.PrecioVenta < producto.PrecioCompra)
            {
                ModelState.AddModelError(
                    nameof(producto.PrecioVenta),
                    $"El precio de venta ({producto.PrecioVenta:0.00}) es menor que el precio de compra ({producto.PrecioCompra:0.00}). Auméntalo para evitar vender por debajo del costo.");
            }

            if (!esEdicion && producto.StockActual < 0)
            {
                ModelState.AddModelError(
                    nameof(producto.StockActual),
                    "El stock inicial no puede ser negativo. Escribe 0 o un número entero positivo.");
            }

            if (producto.StockMinimo < 0)
            {
                ModelState.AddModelError(
                    nameof(producto.StockMinimo),
                    "El stock mínimo no puede ser negativo. Escribe 0 o un número entero positivo.");
            }

            if (producto.PorcentajeImpuesto < 0 || producto.PorcentajeImpuesto > 100)
            {
                ModelState.AddModelError(
                    nameof(producto.PorcentajeImpuesto),
                    "El porcentaje de impuesto debe estar entre 0 y 100.");
            }
        }

        private int? ObtenerUsuarioIdActual()
        {
            var valorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(valorId, out int idUsuario) ? idUsuario : null;
        }

        private static void CalcularPrecioNeto(Producto producto)
        {
            if (producto.AplicaImpuesto && producto.PorcentajeImpuesto > 0)
            {
                var factor = 1 + (producto.PorcentajeImpuesto / 100m);
                producto.PrecioNeto = Math.Round(producto.PrecioVenta * factor, 2);
            }
            else
            {
                producto.PrecioNeto = Math.Round(producto.PrecioVenta, 2);
            }
        }

        private static string? ValidarImagen(IFormFile archivo)
        {
            string[] extensionesPermitidas = [".jpg", ".jpeg", ".png", ".webp"];
            var extension = Path.GetExtension(archivo.FileName).ToLowerInvariant();

            if (!extensionesPermitidas.Contains(extension))
            {
                return "Formato de imagen no válido: solo se permiten archivos JPG, JPEG, PNG o WEBP.";
            }

            const long tamanoMaximoBytes = 3 * 1024 * 1024; // 3 MB
            if (archivo.Length > tamanoMaximoBytes)
            {
                return "La imagen supera el límite de 3 MB. Selecciona o comprime una imagen más liviana.";
            }

            return null;
        }

        private async Task<string> GuardarImagenAsync(IFormFile archivo)
        {
            var carpetaDestino = Path.Combine(
                _webHostEnvironment.WebRootPath,
                "images",
                "productos");

            Directory.CreateDirectory(carpetaDestino);

            var extension = Path.GetExtension(archivo.FileName).ToLowerInvariant();
            var nombreArchivo = $"{Guid.NewGuid()}{extension}";
            var rutaCompleta = Path.Combine(carpetaDestino, nombreArchivo);

            using var stream = new FileStream(rutaCompleta, FileMode.Create);
            await archivo.CopyToAsync(stream);

            return $"/images/productos/{nombreArchivo}";
        }

        private void EliminarImagenAnterior(string? imagenUrl)
        {
            if (string.IsNullOrWhiteSpace(imagenUrl))
            {
                return;
            }

            var rutaRelativa = imagenUrl.TrimStart('/')
                .Replace('/', Path.DirectorySeparatorChar);
            var rutaCompleta = Path.Combine(_webHostEnvironment.WebRootPath, rutaRelativa);

            if (System.IO.File.Exists(rutaCompleta))
            {
                System.IO.File.Delete(rutaCompleta);
            }
        }
    }
}