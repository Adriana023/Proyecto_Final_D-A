using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaVentasInventario.Data;
using SistemaVentasInventario.Models;

namespace SistemaVentasInventario.Controllers
{
    [Authorize(Roles = "Administrador,Vendedor")]
    public class ClientesController : Controller
    {
        private readonly AppDbContext _appDbContext;

        public ClientesController(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }

        // Mostrar la lista de clientes
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var clientes = await _appDbContext.Clientes
                .OrderBy(c => c.Apellidos)
                .ThenBy(c => c.Nombres)
                .ToListAsync();

            return View(clientes);
        }

        // Cargar el formulario para registrar un cliente
        [HttpGet]
        public IActionResult Crear()
        {
            return View(new Cliente());
        }

        // Guardar un cliente en la base de datos
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(Cliente cliente)
        {
            NormalizarDocumentoCliente(cliente);

            // Revalidar con ModelState tras normalizar TipoDocumento y NumeroDocumento
            ModelState.Clear();
            TryValidateModel(cliente);

            bool documentoExiste = await _appDbContext.Clientes
                .AnyAsync(c => c.NumeroDocumento == cliente.NumeroDocumento);

            if (documentoExiste)
            {
                ModelState.AddModelError(
                    nameof(cliente.NumeroDocumento),
                    "Ya existe un cliente con ese número de documento.");
            }

            if (ModelState.IsValid)
            {
                _appDbContext.Clientes.Add(cliente);
                await _appDbContext.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            return View(cliente);
        }

        // Cargar el formulario para editar un cliente
        [HttpGet]
        public async Task<IActionResult> Editar(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var cliente = await _appDbContext.Clientes.FindAsync(id);

            if (cliente == null)
            {
                return NotFound();
            }

            return View(cliente);
        }

        // Guardar cambios del cliente
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar(int id, Cliente cliente)
        {
            if (id != cliente.Id)
            {
                return NotFound();
            }

            var clienteGuardado = await _appDbContext.Clientes.FindAsync(id);

            if (clienteGuardado == null)
            {
                return NotFound();
            }

            NormalizarDocumentoCliente(cliente);

            ModelState.Clear();
            TryValidateModel(cliente);

            bool documentoExiste = await _appDbContext.Clientes
                .AnyAsync(c => c.NumeroDocumento == cliente.NumeroDocumento
                    && c.Id != id);

            if (documentoExiste)
            {
                ModelState.AddModelError(
                    nameof(cliente.NumeroDocumento),
                    "Ese número de documento ya está registrado para otro cliente.");
            }

            if (!ModelState.IsValid)
            {
                return View(cliente);
            }

            clienteGuardado.Nombres = cliente.Nombres;
            clienteGuardado.Apellidos = cliente.Apellidos;
            clienteGuardado.TipoDocumento = cliente.TipoDocumento;
            clienteGuardado.NumeroDocumento = cliente.NumeroDocumento;
            clienteGuardado.Telefono = cliente.Telefono;
            clienteGuardado.Correo = cliente.Correo;
            clienteGuardado.Direccion = cliente.Direccion;

            await _appDbContext.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // Activar o desactivar un cliente
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> CambiarEstado(int id)
        {
            var cliente = await _appDbContext.Clientes.FindAsync(id);

            if (cliente == null)
            {
                return NotFound();
            }

            cliente.Activo = !cliente.Activo;

            await _appDbContext.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        private static void NormalizarDocumentoCliente(Cliente cliente)
        {
            cliente.TipoDocumento = (cliente.TipoDocumento ?? "DNI").Trim().ToUpperInvariant();
            cliente.NumeroDocumento = (cliente.NumeroDocumento ?? string.Empty)
                .Replace(" ", "")
                .Trim()
                .ToUpperInvariant();
        }
    }
}