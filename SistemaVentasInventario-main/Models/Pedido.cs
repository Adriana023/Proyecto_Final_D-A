using System.ComponentModel.DataAnnotations;

namespace SistemaVentasInventario.Models
{
    public class Pedido : IValidatableObject
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "El número de pedido es obligatorio.")]
        [StringLength(30)]
        public string NumeroPedido { get; set; } = string.Empty;

        [DataType(DataType.Date)]
        public DateTime Fecha { get; set; } = DateTime.Now;

        [DataType(DataType.Date)]
        public DateTime? FechaEntrega { get; set; }

        public int ClienteId { get; set; }

        public Cliente Cliente { get; set; } = null!;

        public int UsuarioId { get; set; }

        public Usuario Usuario { get; set; } = null!;

        [Range(typeof(decimal), "0", "9999999999999999.99",
            ErrorMessage = "El total no puede ser negativo.")]
        public decimal Total { get; set; }

        [Range(typeof(decimal), "0", "9999999999999999.99",
            ErrorMessage = "El adelanto no puede ser negativo.")]
        public decimal Adelanto { get; set; }

        [Required(ErrorMessage = "El estado es obligatorio.")]
        [StringLength(30)]
        public string Estado { get; set; } = "Pendiente";

        [StringLength(500)]
        public string? Observaciones { get; set; }

        public ICollection<DetallePedido> Detalles { get; set; } = new List<DetallePedido>();

        public Venta? Venta { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var hoy = DateTime.Today;
            var fechaBase = Fecha == default ? hoy : Fecha.Date;
            var fechaMinimaPedido = hoy.AddDays(-30);
            var anioMaximoPermitido = hoy.Year + 1;

            if (fechaBase.Year > anioMaximoPermitido || fechaBase > hoy.AddDays(1))
            {
                yield return new ValidationResult(
                    $"Error en la fecha del pedido ({fechaBase:dd/MM/yyyy}): no se permiten fechas futuras ni años lejanos (máximo año {anioMaximoPermitido}).",
                    new[] { nameof(Fecha) });
            }
            else if (fechaBase < fechaMinimaPedido)
            {
                yield return new ValidationResult(
                    $"Error en la fecha del pedido ({fechaBase:dd/MM/yyyy}): no puede ser anterior al {fechaMinimaPedido:dd/MM/yyyy}.",
                    new[] { nameof(Fecha) });
            }

            if (FechaEntrega.HasValue)
            {
                var entrega = FechaEntrega.Value.Date;
                var fechaMaximaEntrega = hoy.AddYears(1);

                if (entrega.Year > 9999 || entrega.Year > anioMaximoPermitido || entrega > fechaMaximaEntrega)
                {
                    yield return new ValidationResult(
                        $"Error en la fecha de entrega ({entrega:dd/MM/yyyy}): el año no puede ser tan lejano (ej. 3200). Debe ser entre {hoy:dd/MM/yyyy} y {fechaMaximaEntrega:dd/MM/yyyy}.",
                        new[] { nameof(FechaEntrega) });
                }
                else if (entrega < fechaBase)
                {
                    yield return new ValidationResult(
                        $"Error en la fecha de entrega ({entrega:dd/MM/yyyy}): no puede ser anterior a la fecha del pedido ({fechaBase:dd/MM/yyyy}).",
                        new[] { nameof(FechaEntrega) });
                }
            }
        }
    }
}