using System.ComponentModel.DataAnnotations;

namespace SistemaVentasInventario.Models
{
    public class MovimientoInventario
    {
        public int Id { get; set; }

        [Required]
        public int ProductoId { get; set; }

        public Producto? Producto { get; set; }

        public int UsuarioId { get; set; }

        public Usuario? Usuario { get; set; }

        [Required]
        [StringLength(30)]
        public string TipoMovimiento { get; set; } = string.Empty; // "Entrada" o "Salida"

        [Range(1, int.MaxValue)]
        public int Cantidad { get; set; }

        public int StockAnterior { get; set; }

        public int StockNuevo { get; set; }

        public DateTime Fecha { get; set; } = DateTime.Now;

        [Required]
        [StringLength(250)]
        public string Motivo { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Referencia { get; set; }
    }
}