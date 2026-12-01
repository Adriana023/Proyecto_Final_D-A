using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaVentasInventario.Data;
using SistemaVentasInventario.Models;
using SistemaVentasInventario.ViewModels;

namespace SistemaVentasInventario.Controllers
{
    [Authorize(Roles = "Administrador")]
    public class UsuariosController : Controller
    {
        private readonly AppDbContext _appDbContext;
        private readonly IPasswordHasher<Usuario> _passwordHasher;

        private static readonly Regex RegexDosPalabrasLetras =
            new(@"^[A-Za-zÁÉÍÓÚÜáéíóúüÑñ]+(?: [A-Za-zÁÉÍÓÚÜáéíóúüÑñ]+)?$", RegexOptions.Compiled);

        private static readonly Regex RegexMismaLetraRepetida =
            new(@"(.)\1{2,}", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex RegexConsonantesSeguidas =
            new(@"[^AEIOUÁÉÍÓÚÜaeiouáéíóúü]{5,}", RegexOptions.Compiled);

        private static readonly Regex RegexUsuarioAlfanumerico =
            new(@"^[A-Za-zÑñ0-9]{3,20}$", RegexOptions.Compiled);

        private static readonly Regex RegexTieneLetra =
            new(@"[A-Za-zÑñ]", RegexOptions.Compiled);

        private static readonly Regex RegexSoloUnCaracterRepetido =
            new(@"^(.)\1+$", RegexOptions.Compiled);

        private static readonly Regex RegexCorreoEstricto =
            new(@"^[A-Za-z0-9]+@[A-Za-z0-9]+\.[A-Za-z]{2,8}$", RegexOptions.Compiled);

        private static readonly Regex RegexTieneLetraAscii =
            new(@"[A-Za-z]", RegexOptions.Compiled);

        private static readonly HashSet<string> PalabrasProhibidas =
            new(StringComparer.OrdinalIgnoreCase) { "arroz" };

        public UsuariosController(
            AppDbContext appDbContext,
            IPasswordHasher<Usuario> passwordHasher)
        {
            _appDbContext = appDbContext;
            _passwordHasher = passwordHasher;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var usuarios = await _appDbContext.Usuarios
                .Include(u => u.Rol)
                .OrderBy(u => u.Apellidos)
                .ThenBy(u => u.Nombres)
                .ToListAsync();

            return View(usuarios);
        }

        [HttpGet]
        public async Task<IActionResult> Crear()
        {
            await CargarRolesAsync();
            return View(new UsuarioCrearVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(UsuarioCrearVM modelo)
        {
            modelo.Nombres = NormalizarDosPalabras(modelo.Nombres);
            modelo.Apellidos = NormalizarDosPalabras(modelo.Apellidos);
            modelo.TipoDocumento = (modelo.TipoDocumento ?? "DNI").Trim().ToUpperInvariant();
            modelo.NumeroDocumento = (modelo.NumeroDocumento ?? string.Empty).Replace(" ", "").Trim().ToUpperInvariant();
            modelo.NombreUsuario = (modelo.NombreUsuario ?? string.Empty).Trim();
            modelo.Correo = (modelo.Correo ?? string.Empty).Trim().ToLowerInvariant();

            ValidarCamposUsuario(
                modelo.Nombres,
                modelo.Apellidos,
                modelo.NombreUsuario,
                modelo.Correo,
                nameof(modelo.Nombres),
                nameof(modelo.Apellidos),
                nameof(modelo.NombreUsuario),
                nameof(modelo.Correo));

            if (await _appDbContext.Usuarios.AnyAsync(
                u => u.NombreUsuario.ToLower() == modelo.NombreUsuario.ToLower()))
            {
                ModelState.AddModelError(
                    nameof(modelo.NombreUsuario),
                    "Ese nombre de usuario ya está registrado.");
            }

            if (await _appDbContext.Usuarios.AnyAsync(
                u => u.Correo.ToLower() == modelo.Correo))
            {
                ModelState.AddModelError(
                    nameof(modelo.Correo),
                    "Ese correo ya está registrado.");
            }

            bool rolExiste = await _appDbContext.Roles
                .AnyAsync(r => r.Id == modelo.RolId);

            if (!rolExiste)
            {
                ModelState.AddModelError(
                    nameof(modelo.RolId),
                    "Selecciona un rol.");
            }

            if (!ModelState.IsValid)
            {
                await CargarRolesAsync();
                return View(modelo);
            }

            Usuario usuario = new Usuario
            {
                Nombres = modelo.Nombres,
                Apellidos = modelo.Apellidos,
                TipoDocumento = modelo.TipoDocumento,
                NumeroDocumento = modelo.NumeroDocumento,
                NombreUsuario = modelo.NombreUsuario,
                Correo = modelo.Correo,
                RolId = modelo.RolId,
                Activo = true
            };

            usuario.PasswordHash = _passwordHasher.HashPassword(
                usuario,
                modelo.Password);

            _appDbContext.Usuarios.Add(usuario);
            await _appDbContext.SaveChangesAsync();

            TempData["Mensaje"] = "Usuario creado correctamente.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Editar(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var usuario = await _appDbContext.Usuarios.FindAsync(id);
            if (usuario == null)
            {
                return NotFound();
            }

            await CargarRolesAsync();

            UsuarioEditarVM modelo = new UsuarioEditarVM
            {
                Id = usuario.Id,
                Nombres = usuario.Nombres,
                Apellidos = usuario.Apellidos,
                TipoDocumento = usuario.TipoDocumento,
                NumeroDocumento = usuario.NumeroDocumento,
                NombreUsuario = usuario.NombreUsuario,
                Correo = usuario.Correo,
                RolId = usuario.RolId,
                Activo = usuario.Activo
            };

            return View(modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar(int id, UsuarioEditarVM modelo)
        {
            if (id != modelo.Id)
            {
                return NotFound();
            }

            var usuario = await _appDbContext.Usuarios.FindAsync(id);
            if (usuario == null)
            {
                return NotFound();
            }

            modelo.Nombres = NormalizarDosPalabras(modelo.Nombres);
            modelo.Apellidos = NormalizarDosPalabras(modelo.Apellidos);
            modelo.TipoDocumento = (modelo.TipoDocumento ?? "DNI").Trim().ToUpperInvariant();
            modelo.NumeroDocumento = (modelo.NumeroDocumento ?? string.Empty).Replace(" ", "").Trim().ToUpperInvariant();
            modelo.NombreUsuario = (modelo.NombreUsuario ?? string.Empty).Trim();
            modelo.Correo = (modelo.Correo ?? string.Empty).Trim().ToLowerInvariant();

            ValidarCamposUsuario(
                modelo.Nombres,
                modelo.Apellidos,
                modelo.NombreUsuario,
                modelo.Correo,
                nameof(modelo.Nombres),
                nameof(modelo.Apellidos),
                nameof(modelo.NombreUsuario),
                nameof(modelo.Correo));

            if (await _appDbContext.Usuarios.AnyAsync(
                u => u.Id != id &&
                     u.NombreUsuario.ToLower() == modelo.NombreUsuario.ToLower()))
            {
                ModelState.AddModelError(
                    nameof(modelo.NombreUsuario),
                    "Ese nombre de usuario ya está registrado.");
            }

            if (await _appDbContext.Usuarios.AnyAsync(
                u => u.Id != id &&
                     u.Correo.ToLower() == modelo.Correo))
            {
                ModelState.AddModelError(
                    nameof(modelo.Correo),
                    "Ese correo ya está registrado.");
            }

            var rolNuevo = await _appDbContext.Roles
                .FirstOrDefaultAsync(r => r.Id == modelo.RolId);

            if (rolNuevo == null)
            {
                ModelState.AddModelError(
                    nameof(modelo.RolId),
                    "Selecciona un rol.");
            }

            var rolActualNombre = await _appDbContext.Roles
                .Where(r => r.Id == usuario.RolId)
                .Select(r => r.Nombre)
                .FirstOrDefaultAsync();

            if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var administradorActualId) &&
                usuario.Id == administradorActualId &&
                (!modelo.Activo || modelo.RolId != usuario.RolId))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "No puedes desactivar tu cuenta ni quitarte el rol de Administrador.");
            }

            bool eraAdminActivo = usuario.Activo && rolActualNombre == "Administrador";
            bool seraAdminActivo = modelo.Activo && rolNuevo?.Nombre == "Administrador";

            if (eraAdminActivo && !seraAdminActivo)
            {
                bool existeOtroAdminActivo = await _appDbContext.Usuarios
                    .AnyAsync(u => u.Id != usuario.Id &&
                                   u.Activo &&
                                   u.Rol != null &&
                                   u.Rol.Nombre == "Administrador");

                if (!existeOtroAdminActivo)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Debe quedar al menos un Administrador activo.");
                }
            }

            if (!ModelState.IsValid)
            {
                await CargarRolesAsync();
                return View(modelo);
            }

            usuario.Nombres = modelo.Nombres;
            usuario.Apellidos = modelo.Apellidos;
            usuario.TipoDocumento = modelo.TipoDocumento;
            usuario.NumeroDocumento = modelo.NumeroDocumento;
            usuario.NombreUsuario = modelo.NombreUsuario;
            usuario.Correo = modelo.Correo;
            usuario.RolId = modelo.RolId;
            usuario.Activo = modelo.Activo;

            if (!string.IsNullOrWhiteSpace(modelo.NuevaPassword))
            {
                usuario.PasswordHash = _passwordHasher.HashPassword(
                    usuario,
                    modelo.NuevaPassword);
            }

            await _appDbContext.SaveChangesAsync();

            TempData["Mensaje"] = "Usuario actualizado correctamente.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Eliminar(int id)
        {
            var usuario = await _appDbContext.Usuarios
                .Include(u => u.Rol)
                .FirstOrDefaultAsync(u => u.Id == id);

            if (usuario == null)
            {
                return NotFound();
            }

            if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioActualId) &&
                usuario.Id == usuarioActualId)
            {
                TempData["Error"] = "No puedes eliminar tu propia cuenta mientras tienes sesión iniciada.";
                return RedirectToAction(nameof(Editar), new { id });
            }

            if (string.Equals(usuario.Rol?.Nombre, "Administrador", StringComparison.OrdinalIgnoreCase))
            {
                bool existeOtroAdminActivo = await _appDbContext.Usuarios
                    .AnyAsync(u => u.Id != usuario.Id &&
                                   u.Activo &&
                                   u.Rol != null &&
                                   u.Rol.Nombre == "Administrador");

                if (!existeOtroAdminActivo)
                {
                    TempData["Error"] = "Debe quedar al menos un Administrador activo en el sistema.";
                    return RedirectToAction(nameof(Editar), new { id });
                }
            }

            try
            {
                _appDbContext.Usuarios.Remove(usuario);
                await _appDbContext.SaveChangesAsync();
                TempData["Mensaje"] = "Cuenta eliminada correctamente.";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException)
            {
                TempData["Error"] = "No se puede eliminar la cuenta porque tiene registros asociados en el sistema.";
                return RedirectToAction(nameof(Editar), new { id });
            }
        }

        private static string NormalizarDosPalabras(string? valor)
        {
            var limpio = Regex.Replace((valor ?? string.Empty).Trim(), @"\s+", " ");
            var partes = limpio.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (partes.Length > 2)
            {
                limpio = $"{partes[0]} {partes[1]}";
            }
            return limpio;
        }

        private void ValidarCamposUsuario(
            string nombres,
            string apellidos,
            string nombreUsuario,
            string correo,
            string propNombres,
            string propApellidos,
            string propUsuario,
            string propCorreo)
        {
            if (string.IsNullOrWhiteSpace(nombres))
            {
                ModelState.AddModelError(propNombres, "El campo Nombres es obligatorio y debe estar lleno.");
            }
            else if (!EsValidoDosNombresOApellidos(nombres))
            {
                ModelState.AddModelError(propNombres, "Nombres inválido: hasta 2 palabras solo con letras, sin símbolos ni textos sin sentido.");
            }

            if (string.IsNullOrWhiteSpace(apellidos))
            {
                ModelState.AddModelError(propApellidos, "El campo Apellidos es obligatorio y debe estar lleno.");
            }
            else if (!EsValidoDosNombresOApellidos(apellidos))
            {
                ModelState.AddModelError(propApellidos, "Apellidos inválido: hasta 2 palabras solo con letras, sin símbolos ni textos sin sentido.");
            }

            if (string.IsNullOrWhiteSpace(nombreUsuario))
            {
                ModelState.AddModelError(propUsuario, "El nombre de usuario es obligatorio y debe estar lleno.");
            }
            else if (!RegexUsuarioAlfanumerico.IsMatch(nombreUsuario) ||
                     !RegexTieneLetra.IsMatch(nombreUsuario) ||
                     RegexSoloUnCaracterRepetido.IsMatch(nombreUsuario))
            {
                ModelState.AddModelError(propUsuario,
                    "El nombre de usuario debe tener entre 3 y 20 caracteres, incluir al menos una letra y usar solo letras y números (sin espacios, puntos ni guiones).");
            }

            if (string.IsNullOrWhiteSpace(correo))
            {
                ModelState.AddModelError(propCorreo, "El correo es obligatorio y debe estar lleno.");
            }
            else if (!EsCorreoValido(correo))
            {
                ModelState.AddModelError(propCorreo,
                    "Correo inválido: no se permiten ceros, espacios, guiones ni puntos extra (ej. correo@dominio.com).");
            }
        }

        private static bool EsCorreoValido(string correo)
        {
            if (string.IsNullOrWhiteSpace(correo) ||
                correo.Contains(' ') ||
                correo.Contains('-') ||
                correo.Contains('_') ||
                correo.Count(c => c == '.') != 1 ||
                !RegexCorreoEstricto.IsMatch(correo))
            {
                return false;
            }

            var partesArroba = correo.Split('@');
            if (partesArroba.Length != 2)
            {
                return false;
            }

            var local = partesArroba[0];
            var dominioNombre = partesArroba[1].Split('.')[0];

            static bool EsRellenoOCeros(string texto) =>
                string.IsNullOrWhiteSpace(texto) ||
                texto.All(c => c == '0') ||
                RegexSoloUnCaracterRepetido.IsMatch(texto) ||
                !RegexTieneLetraAscii.IsMatch(texto);

            return !EsRellenoOCeros(local) && !EsRellenoOCeros(dominioNombre);
        }

        private static bool EsValidoDosNombresOApellidos(string valor)
        {
            if (valor.Length < 2 || valor.Length > 60 || !RegexDosPalabrasLetras.IsMatch(valor))
            {
                return false;
            }

            var palabras = valor.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (palabras.Length == 0 || palabras.Length > 2)
            {
                return false;
            }

            foreach (var palabra in palabras)
            {
                if (palabra.Length < 2 ||
                    PalabrasProhibidas.Contains(palabra) ||
                    RegexMismaLetraRepetida.IsMatch(palabra) ||
                    RegexConsonantesSeguidas.IsMatch(palabra))
                {
                    return false;
                }
            }

            return true;
        }

        private async Task CargarRolesAsync()
        {
            ViewBag.Roles = await _appDbContext.Roles
                .OrderBy(r => r.Nombre)
                .ToListAsync();
        }
    }
}