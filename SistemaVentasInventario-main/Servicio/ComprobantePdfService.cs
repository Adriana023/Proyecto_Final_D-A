using Microsoft.AspNetCore.Hosting;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SistemaVentasInventario.Models;

namespace SistemaVentasInventario.Servicio
{
    public class ComprobantePdfService
    {
        private readonly string _rutaLogo;

        private const string ColorMarino = "#1E3D59";
        private const string ColorNaranja = "#E87A24";
        private const string ColorVerde = "#1B7A3D";
        private const string ColorMostaza = "#F4B41A";

        public ComprobantePdfService(IWebHostEnvironment env)
        {
            _rutaLogo = Path.Combine(env.WebRootPath, "images", "CyCr_logo.png");
        }

        public byte[] GenerarComprobantePdf(Comprobante comprobante)
        {
            var venta = comprobante.Venta;
            var cliente = venta?.Cliente;

            string clienteNombre = cliente != null
                ? $"{cliente.Apellidos}, {cliente.Nombres}".Trim(' ', ',')
                : "Cliente general";

            string clienteDocumento = cliente != null && !string.IsNullOrWhiteSpace(cliente.NumeroDocumento)
                ? (string.IsNullOrWhiteSpace(cliente.TipoDocumento)
                    ? cliente.NumeroDocumento
                    : $"{cliente.TipoDocumento}: {cliente.NumeroDocumento}")
                : string.Empty;

            string vendedorNombre = venta?.Usuario != null
                ? $"{venta.Usuario.Nombres} {venta.Usuario.Apellidos}".Trim()
                : "Sistema";

            var detalles = venta?.Detalles?.ToList() ?? new List<DetalleVenta>();
            bool existeLogo = File.Exists(_rutaLogo);

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(30);
                    page.DefaultTextStyle(x => x
                        .FontSize(10)
                        .FontColor(Colors.Grey.Darken4));

                    // Encabezado del comprobante con logo y estilo editorial
                    page.Header().Column(col =>
                    {
                        col.Item().Row(row =>
                        {
                            if (existeLogo)
                            {
                                row.ConstantItem(72)
                                    .PaddingRight(10)
                                    .AlignMiddle()
                                    .Image(_rutaLogo)
                                    .FitArea();
                            }

                            row.RelativeItem().AlignMiddle().Column(left =>
                            {
                                left.Item().Text("Colores & Creaciones")
                                    .FontSize(17)
                                    .Bold()
                                    .LetterSpacing(0.04f)
                                    .FontColor(ColorMarino);

                                left.Item().PaddingTop(1)
                                    .Text("CERÁMICA UTILITARIA — VENTAS E INVENTARIO")
                                    .FontSize(8.5f)
                                    .SemiBold()
                                    .LetterSpacing(0.06f)
                                    .FontColor(ColorNaranja);

                                left.Item().PaddingTop(4)
                                    .Text("Documento interno de control · No válido como comprobante SUNAT")
                                    .FontSize(8)
                                    .Italic()
                                    .FontColor(Colors.Grey.Darken1);
                            });

                            row.ConstantItem(190)
                                .Border(1.5f)
                                .BorderColor(ColorMarino)
                                .Padding(8)
                                .Column(box =>
                                {
                                    box.Item().Text(comprobante.Tipo)
                                        .FontSize(9)
                                        .Bold()
                                        .FontColor(ColorMarino);

                                    box.Item().PaddingTop(2)
                                        .Text($"N.º: {comprobante.Numero}")
                                        .FontSize(11)
                                        .Bold()
                                        .FontColor(ColorNaranja);

                                    box.Item().PaddingTop(2)
                                        .Text($"Fecha: {comprobante.FechaEmision:dd/MM/yyyy HH:mm}")
                                        .FontSize(8.5f);
                                });
                        });

                        col.Item().PaddingTop(10).LineHorizontal(2).LineColor(ColorNaranja);
                    });

                    // Cuerpo del comprobante
                    page.Content().PaddingVertical(14).Column(col =>
                    {
                        // Datos del cliente y referencia de venta
                        col.Item().Background(Colors.Grey.Lighten4).Padding(10).Row(row =>
                        {
                            row.RelativeItem().Column(c =>
                            {
                                c.Item().Text(t =>
                                {
                                    t.Span("Cliente: ").SemiBold().FontColor(ColorMarino);
                                    t.Span(clienteNombre);
                                });

                                if (!string.IsNullOrWhiteSpace(clienteDocumento))
                                {
                                    c.Item().PaddingTop(2).Text(t =>
                                    {
                                        t.Span("Documento: ").SemiBold().FontColor(ColorMarino);
                                        t.Span(clienteDocumento);
                                    });
                                }
                            });

                            row.ConstantItem(180).AlignRight().Column(c =>
                            {
                                c.Item().Text(t =>
                                {
                                    t.Span("Venta ID: ").SemiBold().FontColor(ColorMarino);
                                    t.Span($"#{comprobante.VentaId}");
                                });

                                c.Item().PaddingTop(2).Text(t =>
                                {
                                    t.Span("Atendido por: ").SemiBold().FontColor(ColorMarino);
                                    t.Span(vendedorNombre);
                                });
                            });
                        });

                        // Tabla de productos vendidos
                        col.Item().PaddingTop(14).Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(4);
                                columns.ConstantColumn(60);
                                columns.ConstantColumn(85);
                                columns.ConstantColumn(90);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Background(ColorMarino).Padding(6)
                                    .Text("Producto").FontColor(Colors.White).SemiBold();

                                header.Cell().Background(ColorMarino).Padding(6).AlignRight()
                                    .Text("Cant.").FontColor(Colors.White).SemiBold();

                                header.Cell().Background(ColorMarino).Padding(6).AlignRight()
                                    .Text("P. Unit.").FontColor(Colors.White).SemiBold();

                                header.Cell().Background(ColorMarino).Padding(6).AlignRight()
                                    .Text("Subtotal").FontColor(Colors.White).SemiBold();
                            });

                            if (detalles.Any())
                            {
                                foreach (var item in detalles)
                                {
                                    string nombreProducto = item.Producto?.Nombre ?? $"Producto #{item.ProductoId}";
                                    decimal subtotalLinea = item.Subtotal != 0
                                        ? item.Subtotal
                                        : item.Cantidad * item.PrecioUnitario;

                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(6)
                                        .Text(nombreProducto);

                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(6).AlignRight()
                                        .Text(item.Cantidad.ToString());

                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(6).AlignRight()
                                        .Text($"S/ {item.PrecioUnitario:N2}");

                                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(6).AlignRight()
                                        .Text($"S/ {subtotalLinea:N2}");
                                }
                            }
                            else
                            {
                                table.Cell().ColumnSpan(4).Padding(8).AlignCenter()
                                    .Text("Sin detalle de ítems registrado para esta venta.")
                                    .Italic().FontColor(Colors.Grey.Darken1);
                            }
                        });

                        // Observaciones y bloque de totales
                        col.Item().PaddingTop(14).Row(row =>
                        {
                            row.RelativeItem().PaddingRight(16).Column(obs =>
                            {
                                if (!string.IsNullOrWhiteSpace(comprobante.Observaciones))
                                {
                                    obs.Item().Text("Observaciones:").SemiBold().FontColor(ColorMarino);
                                    obs.Item().PaddingTop(2).Text(comprobante.Observaciones);
                                }
                            });

                            row.ConstantItem(230).Table(totales =>
                            {
                                totales.ColumnsDefinition(c =>
                                {
                                    c.RelativeColumn();
                                    c.ConstantColumn(95);
                                });

                                totales.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5)
                                    .Text("Subtotal:").SemiBold().FontColor(ColorMarino);
                                totales.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignRight()
                                    .Text($"S/ {comprobante.Subtotal:N2}");

                                totales.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5)
                                    .Text("Descuento:").SemiBold().FontColor(ColorMarino);
                                totales.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignRight()
                                    .Text($"S/ {comprobante.Descuento:N2}");

                                totales.Cell().Background(ColorMostaza).Padding(7)
                                    .Text("TOTAL:").Bold().FontColor(ColorMarino);
                                totales.Cell().Background(ColorVerde).Padding(7).AlignRight()
                                    .Text($"S/ {comprobante.Total:N2}").Bold().FontColor(Colors.White);
                            });
                        });
                    });

                    // Pie de página
                    page.Footer().AlignCenter().Text(t =>
                    {
                        t.Span("Cerámica Utilitaria · Emitido el ")
                            .FontSize(8).FontColor(Colors.Grey.Darken1);
                        t.Span($"{DateTime.Now:dd/MM/yyyy HH:mm}")
                            .FontSize(8).FontColor(Colors.Grey.Darken1);
                    });
                });
            });

            return document.GeneratePdf();
        }
    }
}