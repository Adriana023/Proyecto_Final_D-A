using System.ComponentModel.DataAnnotations;

namespace SistemaVentasInventario.ViewModels
{
    public class VentaVM
    {
        [Range(1, int.MaxValue, ErrorMessage = "Selecciona un cliente.")]
        [Display(Name = "Cliente")]
        public int ClienteId { get; set; }

        [StringLength(500)]
        [Display(Name = "Observaciones")]
        public string? Observaciones { get; set; }

        public List<DetalleVentaVM> Detalles { get; set; } =
            new List<DetalleVentaVM> { new DetalleVentaVM() };
    }

    public class DetalleVentaVM
    {
        [Display(Name = "Producto")]
        public int ProductoId { get; set; }

        [Display(Name = "Cantidad")]
        public int Cantidad { get; set; } = 1;
    }
}   