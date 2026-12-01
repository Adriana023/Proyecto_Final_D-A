using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace SistemaVentasInventario.ViewModels
{
    public class UsuarioCrearVM : IValidatableObject
    {
        [Required(ErrorMessage = "Ingresa los nombres.")]
        [StringLength(60, MinimumLength = 2,
            ErrorMessage = "Los nombres deben tener entre 2 y 60 caracteres.")]
        [RegularExpression(@"^[A-Za-zÁÉÍÓÚÜáéíóúüÑñ]+(?: [A-Za-zÁÉÍÓÚÜáéíóúüÑñ]+)?$",
            ErrorMessage = "Hasta 2 nombres, solo letras y un espacio entre ellos (sin números ni símbolos).")]
        [Display(Name = "Nombres")]
        public string Nombres { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresa los apellidos.")]
        [StringLength(60, MinimumLength = 2,
            ErrorMessage = "Los apellidos deben tener entre 2 y 60 caracteres.")]
        [RegularExpression(@"^[A-Za-zÁÉÍÓÚÜáéíóúüÑñ]+(?: [A-Za-zÁÉÍÓÚÜáéíóúüÑñ]+)?$",
            ErrorMessage = "Hasta 2 apellidos, solo letras y un espacio entre ellos (sin números ni símbolos).")]
        [Display(Name = "Apellidos")]
        public string Apellidos { get; set; } = string.Empty;

        [Required(ErrorMessage = "Selecciona el tipo de documento.")]
        [Display(Name = "Tipo de documento")]
        public string TipoDocumento { get; set; } = "DNI";

        [Required(ErrorMessage = "Ingresa el número de documento.")]
        [StringLength(20, ErrorMessage = "El número de documento no puede superar los 20 caracteres.")]
        [Display(Name = "Número de documento")]
        public string NumeroDocumento { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresa el nombre de usuario.")]
        [StringLength(20, MinimumLength = 3,
            ErrorMessage = "El nombre de usuario debe tener entre 3 y 20 caracteres.")]
        [RegularExpression(@"^(?=.*[A-Za-zÑñ])[A-Za-zÑñ0-9]{3,20}$",
            ErrorMessage = "El nombre de usuario debe tener entre 3 y 20 caracteres, incluir al menos una letra y usar solo letras y números (sin espacios, puntos ni guiones).")]
        [Display(Name = "Nombre de usuario")]
        public string NombreUsuario { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresa el correo.")]
        [EmailAddress(ErrorMessage = "Ingresa un correo válido.")]
        [StringLength(150)]
        public string Correo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresa una contraseña.")]
        [StringLength(100, MinimumLength = 8,
            ErrorMessage = "La contraseña debe tener al menos 8 caracteres.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña")]
        public string Password { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Selecciona un rol.")]
        [Display(Name = "Rol")]
        public int RolId { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            return DocumentoValidadorHelper.Validar(
                TipoDocumento,
                NumeroDocumento,
                nameof(TipoDocumento),
                nameof(NumeroDocumento));
        }
    }
}