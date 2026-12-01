using System.ComponentModel.DataAnnotations;

namespace SistemaVentasInventario.Models
{
    public class Producto
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Ingresa el código del producto.")]
        [StringLength(20, MinimumLength = 3,
            ErrorMessage = "El código debe tener entre 3 y 20 caracteres.")]
        [RegularExpression(@"^[A-Za-z0-9_-]+$",
            ErrorMessage = "El código solo puede contener letras, números, - o _ (sin espacios ni +).")]
        public string Codigo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingresa el nombre del producto.")]
        [StringLength(50, MinimumLength = 2,
            ErrorMessage = "El nombre debe tener entre 2 y 50 letras.")]
        [RegularExpression(@"^[A-Za-zÁÉÍÓÚÜáéíóúüÑñ]+$",
            ErrorMessage = "El nombre solo puede contener letras (sin +, -, espacios ni números).")]
        public string Nombre { get; set; } = string.Empty;

        [StringLength(120)]
        public string? DescripcionCorta { get; set; }

        [StringLength(500)]
        public string? Descripcion { get; set; }

        [StringLength(100)]
        public string? Categoria { get; set; }

        [StringLength(50)]
        public string? UnidadMedida { get; set; }

        [StringLength(20)]
        public string Moneda { get; set; } = "PEN";

        [Range(typeof(decimal), "0", "9999999999999999.99")]
        public decimal PrecioCompra { get; set; }

        [Range(typeof(decimal), "0", "9999999999999999.99")]
        public decimal PrecioVenta { get; set; }

        public bool AplicaImpuesto { get; set; } = false;

        [Range(0, 100)]
        public decimal PorcentajeImpuesto { get; set; } = 0;

        [Range(typeof(decimal), "0", "9999999999999999.99")]
        public decimal PrecioNeto { get; set; }

        [Range(0, int.MaxValue)]
        public int StockActual { get; set; }

        [Range(0, int.MaxValue)]
        public int StockMinimo { get; set; }

        [StringLength(100)]
        public string? Marca { get; set; }

        [StringLength(100)]
        public string? AlmacenDefault { get; set; }

        [StringLength(150)]
        public string? Proveedor { get; set; }

        [StringLength(10)]
        public string? ClasificacionAbc { get; set; }

        public DateTime? FechaUltimaCompra { get; set; }

        [StringLength(300)]
        public string? ImagenUrl { get; set; }

        public bool Activo { get; set; } = true;

        public ICollection<DetalleVenta> DetallesVenta { get; set; } = new List<DetalleVenta>();

        public ICollection<DetallePedido> DetallesPedido { get; set; } = new List<DetallePedido>();

        public ICollection<MovimientoInventario> MovimientosInventario { get; set; } = new List<MovimientoInventario>();
    }
}