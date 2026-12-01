using System.ComponentModel.DataAnnotations;

namespace SistemaVentasInventario.ViewModels
{
    public class PedidoVM
    {
        [Range(1, int.MaxValue, ErrorMessage = "Selecciona un cliente.")]
        [Display(Name = "Cliente")]
        public int ClienteId { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Fecha estimada de entrega")]
        public DateTime? FechaEntrega { get; set; }

        [Range(typeof(decimal), "0", "9999999999999999.99",
            ErrorMessage = "El adelanto no puede ser negativo.")]
        [Display(Name = "Adelanto")]
        public decimal Adelanto { get; set; }

        [StringLength(500)]
        [Display(Name = "Observaciones")]
        public string? Observaciones { get; set; }

        public List<DetallePedidoVM> Detalles { get; set; } =
            new List<DetallePedidoVM> { new DetallePedidoVM() };
    }

    public class DetallePedidoVM
    {
        [Display(Name = "Producto")]
        public int ProductoId { get; set; }

        [Display(Name = "Cantidad")]
        public int Cantidad { get; set; } = 1;
    }
}