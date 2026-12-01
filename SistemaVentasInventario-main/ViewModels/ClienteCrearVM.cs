using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace SistemaVentasInventario.ViewModels
{
    public class ClienteCrearVM : IValidatableObject
    {
        [Required(ErrorMessage = "Ingresa los nombres.")]
        [StringLength(30, MinimumLength = 2,
            ErrorMessage = "Los nombres deben tener entre 2 y 30 letras.")]
        [RegularExpression(@"^[A-Za-zÁÉÍÓÚÜáéíóúüÑñ]+$",
            ErrorMessage = "Los nombres solo pueden contener letras (sin números, espacios ni símbolos).")]
        [Display(Name = "Nombres")]
        public string Nombres { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresa los apellidos.")]
        [StringLength(30, MinimumLength = 2,
            ErrorMessage = "Los apellidos deben tener entre 2 y 30 letras.")]
        [RegularExpression(@"^[A-Za-zÁÉÍÓÚÜáéíóúüÑñ]+$",
            ErrorMessage = "Los apellidos solo pueden contener letras (sin números, espacios ni símbolos).")]
        [Display(Name = "Apellidos")]
        public string Apellidos { get; set; } = string.Empty;

        [Required(ErrorMessage = "Selecciona el tipo de documento.")]
        [Display(Name = "Tipo de documento")]
        public string TipoDocumento { get; set; } = "DNI";

        [Required(ErrorMessage = "Ingresa el número de documento.")]
        [StringLength(20, ErrorMessage = "El número de documento no puede superar los 20 caracteres.")]
        [Display(Name = "Número de documento")]
        public string NumeroDocumento { get; set; } = string.Empty;

        [StringLength(9, MinimumLength = 7,
            ErrorMessage = "El teléfono debe tener entre 7 y 9 dígitos.")]
        [RegularExpression(@"^\d{7,9}$",
            ErrorMessage = "El teléfono solo puede contener números (sin letras ni espacios).")]
        [Display(Name = "Teléfono")]
        public string? Telefono { get; set; }

        [StringLength(150)]
        [EmailAddress(ErrorMessage = "Ingresa un correo electrónico válido.")]
        [RegularExpression(@"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$",
            ErrorMessage = "Ingresa un correo electrónico válido.")]
        [Display(Name = "Correo")]
        public string? Correo { get; set; }

        [StringLength(150, MinimumLength = 6,
            ErrorMessage = "La dirección debe tener entre 6 y 150 caracteres.")]
        [RegularExpression(@"^(?!.*(.)\1{4,})[A-Za-zÁÉÍÓÚÜáéíóúüÑñ0-9\s#\.\-°/]+$",
            ErrorMessage = "Ingresa una dirección válida sin caracteres repetitivos o no permitidos.")]
        [Display(Name = "Dirección")]
        public string? Direccion { get; set; }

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