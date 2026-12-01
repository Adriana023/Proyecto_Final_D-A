using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using SistemaVentasInventario.ViewModels;

namespace SistemaVentasInventario.Models
{
    public class Cliente : IValidatableObject
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Ingresa los nombres.")]
        [StringLength(30, MinimumLength = 2,
            ErrorMessage = "Los nombres deben tener entre 2 y 30 letras.")]
        [RegularExpression(@"^[A-Za-zÁÉÍÓÚÜáéíóúüÑñ]+$",
            ErrorMessage = "Los nombres solo pueden contener letras (sin números, espacios, puntos, comas ni símbolos).")]
        public string Nombres { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresa los apellidos.")]
        [StringLength(30, MinimumLength = 2,
            ErrorMessage = "Los apellidos deben tener entre 2 y 30 letras.")]
        [RegularExpression(@"^[A-Za-zÁÉÍÓÚÜáéíóúüÑñ]+$",
            ErrorMessage = "Los apellidos solo pueden contener letras (sin números, espacios, puntos, comas ni símbolos).")]
        public string Apellidos { get; set; } = string.Empty;

        [StringLength(10)]
        public string TipoDocumento { get; set; } = "DNI";

        [StringLength(20)]
        public string NumeroDocumento { get; set; } = string.Empty;

        [StringLength(9, MinimumLength = 7,
            ErrorMessage = "El teléfono debe tener entre 7 y 9 dígitos.")]
        [RegularExpression(@"^\d{7,9}$",
            ErrorMessage = "El teléfono solo puede contener números (sin letras ni espacios).")]
        public string? Telefono { get; set; }

        [StringLength(150)]
        [EmailAddress(ErrorMessage = "Ingresa un correo electrónico válido.")]
        [RegularExpression(@"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$",
            ErrorMessage = "Ingresa un correo electrónico válido.")]
        public string? Correo { get; set; }

        [StringLength(150, MinimumLength = 6,
            ErrorMessage = "La dirección debe tener entre 6 y 150 caracteres.")]
        [RegularExpression(@"^(?!.*(.)\1{4,})[A-Za-zÁÉÍÓÚÜáéíóúüÑñ0-9\s#\.\-°/]+$",
            ErrorMessage = "Ingresa una dirección válida sin caracteres repetitivos o no permitidos.")]
        public string? Direccion { get; set; }

        public bool Activo { get; set; } = true;

        public ICollection<Venta> Ventas { get; set; } = new List<Venta>();

        public ICollection<Pedido> Pedidos { get; set; } = new List<Pedido>();

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var palabrasProhibidas = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "arroz"
            };

            if (!string.IsNullOrWhiteSpace(Nombres))
            {
                var limpioNombres = Nombres.Trim().ToLowerInvariant();
                if (palabrasProhibidas.Contains(limpioNombres))
                {
                    yield return new ValidationResult(
                        $"El término \"{Nombres}\" no está permitido en Nombres.",
                        new[] { nameof(Nombres) });
                }
            }

            if (!string.IsNullOrWhiteSpace(Apellidos))
            {
                var limpioApellidos = Apellidos.Trim().ToLowerInvariant();
                if (palabrasProhibidas.Contains(limpioApellidos))
                {
                    yield return new ValidationResult(
                        $"El término \"{Apellidos}\" no está permitido en Apellidos.",
                        new[] { nameof(Apellidos) });
                }
            }

            foreach (var errorDoc in DocumentoValidadorHelper.Validar(
                TipoDocumento,
                NumeroDocumento,
                nameof(TipoDocumento),
                nameof(NumeroDocumento)))
            {
                yield return errorDoc;
            }
        }
    }
}