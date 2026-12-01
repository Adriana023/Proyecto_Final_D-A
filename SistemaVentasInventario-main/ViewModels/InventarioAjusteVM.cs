using System.ComponentModel.DataAnnotations;

namespace SistemaVentasInventario.ViewModels
{
    public class InventarioAjusteVM
    {
        public int ProductoId { get; set; }

        public string Codigo { get; set; } = string.Empty;

        public string NombreProducto { get; set; } = string.Empty;

        public string? Almacen { get; set; }

        public int StockActual { get; set; }

        public int StockMinimo { get; set; }

        [Required(ErrorMessage = "Selecciona el tipo de movimiento.")]
        public string TipoMovimiento { get; set; } = "Entrada";

        [Required(ErrorMessage = "Ingresa una cantidad.")]
        [Range(1, int.MaxValue, ErrorMessage = "La cantidad debe ser mayor a 0.")]
        public int CantidadMovimiento { get; set; }

        [StringLength(200, ErrorMessage = "El motivo no puede exceder los 200 caracteres.")]
        public string? Motivo { get; set; }
    }
}