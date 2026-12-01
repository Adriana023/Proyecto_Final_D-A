using System.ComponentModel.DataAnnotations;
using SistemaVentasInventario.Models;

namespace SistemaVentasInventario.ViewModels
{
    public class ReporteVM
    {
        [DataType(DataType.Date)]
        [Display(Name = "Desde")]
        public DateTime? Desde { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Hasta")]
        public DateTime? Hasta { get; set; }

        public int CantidadVentas { get; set; }

        public decimal TotalVentas { get; set; }

        public int PedidosPendientes { get; set; }

        public int ProductosConStockBajo { get; set; }

        public List<Venta> Ventas { get; set; } = new List<Venta>();

        public List<Pedido> Pedidos { get; set; } = new List<Pedido>();

        public List<Producto> StockBajo { get; set; } = new List<Producto>();
    }
}