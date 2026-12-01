using SistemaVentasInventario.Models;

namespace SistemaVentasInventario.ViewModels
{
    public class InicioVM
    {
        public int ProductosActivos { get; set; }

        public int VentasHoyCantidad { get; set; }

        public decimal VentasHoyTotal { get; set; }

        public int PedidosPendientes { get; set; }

        public int ProductosStockBajoCantidad { get; set; }

        public List<Venta> VentasRecientes { get; set; } =
            new List<Venta>();

        public List<Producto> ProductosStockBajo { get; set; } =
            new List<Producto>();
    }
}