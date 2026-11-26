using System.Globalization;
using PosPrincesa.Aplicacion.Dtos;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Enumeraciones;
using PosPrincesa.Dominio.Errores;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PosPrincesa.Infraestructura.Exportacion;

/// <summary>
/// PDF del estado de cuenta (RF-38) con QuestPDF, licencia Community (D-62): el negocio y el proyecto
/// personal están por debajo del límite de ingresos. QuestPDF trabaja sin conexión: no envía datos.
/// </summary>
public sealed partial class Exportador : IExportador
{
    private const string Fuente = "Atkinson Hyperlegible";
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-MX");
    private static readonly Lock Candado = new();
    private static bool _preparado;

    // La de la App si está junto al ejecutable; si no, Lato, que viene con QuestPDF.
    private static string _fuente = "Lato";

    public Task<Resultado> EstadoCuentaPdfAsync(EstadoCuentaDto estado, string ruta, CancellationToken cancelacion = default) =>
        Task.Run(() =>
        {
            try
            {
                Preparar();
                Documento(estado).GeneratePdf(ruta);
                return Resultado.Exito();
            }
            catch (IOException error)
            {
                return Resultado.Falla("pdf.archivo", $"No se pudo guardar el PDF. Revisa que el archivo no esté abierto en otro programa. ({error.Message})");
            }
            catch (UnauthorizedAccessException)
            {
                return Resultado.Falla("pdf.permiso", "No se puede guardar en esa carpeta. Elige otra, por ejemplo Documentos.");
            }
        }, cancelacion);

    // La licencia y la fuente se fijan una sola vez. La fuente es la de la App (Recursos/Fuentes), si está.
    private static void Preparar()
    {
        lock (Candado)
        {
            if (_preparado)
            {
                return;
            }

            QuestPDF.Settings.License = LicenseType.Community;
            var carpeta = Path.Combine(AppContext.BaseDirectory, "Recursos", "Fuentes");
            if (Directory.Exists(carpeta))
            {
                foreach (var archivo in Directory.EnumerateFiles(carpeta, "AtkinsonHyperlegible-*.ttf"))
                {
                    using var flujo = File.OpenRead(archivo);
                    QuestPDF.Drawing.FontManager.RegisterFontFromStream(flujo);
                    _fuente = Fuente;
                }
            }

            _preparado = true;
        }
    }

    private static Document Documento(EstadoCuentaDto e) => Document.Create(documento => documento.Page(pagina =>
    {
        pagina.Size(PageSizes.Letter);
        pagina.Margin(36);
        pagina.DefaultTextStyle(t => t.FontFamily(_fuente).FontSize(10).FontColor(Colors.Black));

        pagina.Header().Column(columna =>
        {
            columna.Item().Row(fila =>
            {
                fila.RelativeItem().AlignMiddle().Text(e.NombreNegocio).FontSize(18).Bold();
                fila.RelativeItem().AlignRight().Column(c =>
                {
                    c.Item().AlignRight().Text("ESTADO DE CUENTA").FontSize(14).Bold().FontColor("#8A0F15");
                    c.Item().AlignRight().Text($"Del {Fecha(e.Desde)} al {Fecha(e.Hasta)}");
                    c.Item().AlignRight().Text($"Emitido: {e.EmitidoLocal.ToString("d MMM yyyy, HH:mm", Espanol)} · {e.EmitidoPor}").FontSize(9).FontColor(Colors.Grey.Darken2);
                });
            });
            columna.Item().PaddingTop(8).LineHorizontal(1.5f);
        });

        pagina.Content().PaddingTop(12).Column(columna =>
        {
            columna.Spacing(10);
            columna.Item().Row(fila =>
            {
                fila.RelativeItem().Column(c =>
                {
                    Dato(c, "Cliente", e.Cliente);
                    Dato(c, "Tipo", e.TipoCliente);
                    Dato(c, "Teléfono", e.Telefono ?? "—");
                });
                fila.RelativeItem().Column(c =>
                {
                    Dato(c, "Límite de crédito", e.LimiteCredito.ToString());
                    Dato(c, "Plazo para pagar", e.LimiteCredito.EsCero ? "Sin crédito" : $"{e.PlazoDias} días");
                    Dato(c, "Disponible", e.Disponible.ToString());
                });
            });

            columna.Item().Row(fila =>
            {
                fila.Spacing(8);
                Resumen(fila, "Saldo anterior", e.SaldoAnterior.ToString(), resaltado: false);
                Resumen(fila, "Cargos (ventas a crédito)", $"+{e.Cargos}", resaltado: false);
                Resumen(fila, "Abonos", $"−{e.Abonos}", resaltado: false);
                Resumen(fila, "Saldo actual", e.SaldoActual.ToString(), resaltado: true);
            });

            columna.Item().PaddingTop(6).Text("Movimientos").FontSize(12).Bold();
            columna.Item().Table(tabla =>
            {
                tabla.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(52);
                    c.RelativeColumn();
                    c.ConstantColumn(56);
                    c.ConstantColumn(70);
                    c.ConstantColumn(70);
                    c.ConstantColumn(70);
                });
                tabla.Header(h =>
                {
                    foreach (var (texto, derecha) in new[] { ("Fecha", false), ("Concepto", false), ("Folio", false), ("Cargo", true), ("Abono", true), ("Saldo", true) })
                    {
                        var celda = h.Cell().Background(Colors.Grey.Lighten3).Padding(4);
                        (derecha ? celda.AlignRight() : celda).Text(texto).Bold();
                    }
                });
                if (e.Movimientos.Count == 0)
                {
                    tabla.Cell().ColumnSpan(6).Padding(4).Text("Sin movimientos en este periodo.").FontColor(Colors.Grey.Darken2);
                }

                foreach (var m in e.Movimientos)
                {
                    tabla.Cell().Padding(4).Text(m.FechaLocal.ToString("d MMM", Espanol));
                    tabla.Cell().Padding(4).Text(m.Concepto);
                    tabla.Cell().Padding(4).Text(m.Folio);
                    tabla.Cell().Padding(4).AlignRight().Text(m.Cargo?.ToString() ?? string.Empty);
                    tabla.Cell().Padding(4).AlignRight().Text(m.Abono?.ToString() ?? string.Empty);
                    tabla.Cell().Padding(4).AlignRight().Text(m.Saldo.ToString());
                }

                tabla.Cell().ColumnSpan(3).Background(Colors.Grey.Lighten3).Padding(4).Text("Totales del periodo").Bold();
                tabla.Cell().Background(Colors.Grey.Lighten3).Padding(4).AlignRight().Text(e.Cargos.ToString()).Bold();
                tabla.Cell().Background(Colors.Grey.Lighten3).Padding(4).AlignRight().Text(e.Abonos.ToString()).Bold();
                tabla.Cell().Background(Colors.Grey.Lighten3).Padding(4).AlignRight().Text(e.SaldoActual.ToString()).Bold();
            });

            columna.Item().PaddingTop(6).Text("Tickets con saldo pendiente").FontSize(12).Bold();
            columna.Item().Table(tabla =>
            {
                tabla.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(60);
                    c.ConstantColumn(70);
                    c.ConstantColumn(70);
                    c.RelativeColumn();
                    c.RelativeColumn();
                });
                tabla.Header(h =>
                {
                    foreach (var texto in new[] { "Folio", "Fecha", "Vence", "Saldo", "Estado" })
                    {
                        h.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text(texto).Bold();
                    }
                });
                if (e.TicketsPendientes.Count == 0)
                {
                    tabla.Cell().ColumnSpan(5).Padding(4).Text("No debe nada.").FontColor(Colors.Grey.Darken2);
                }

                foreach (var t in e.TicketsPendientes)
                {
                    tabla.Cell().Padding(4).Text(t.Folio.ToString());
                    tabla.Cell().Padding(4).Text(t.FechaVenta.ToString("d MMM", Espanol));
                    tabla.Cell().Padding(4).Text(t.Vencimiento.ToString("d MMM", Espanol));
                    tabla.Cell().Padding(4).Text(t.Saldo.ToString());
                    var estado = t.Estado switch
                    {
                        EstadoCuenta.Vencida => $"Vencida · {t.DiasAtraso} {(t.DiasAtraso == 1 ? "día" : "días")} de atraso",
                        EstadoCuenta.PorVencer => "Por vencer",
                        _ => "Al corriente",
                    };
                    var texto = tabla.Cell().Padding(4).Text(estado).Bold();
                    if (t.Estado == EstadoCuenta.Vencida)
                    {
                        texto.FontColor("#8A0F15");
                    }
                }
            });

            columna.Item().PaddingTop(4).Text("Los abonos se aplican primero al ticket con saldo más antiguo.").FontSize(9).FontColor(Colors.Grey.Darken2);
            columna.Item().Text("Documento de control interno; no es un comprobante fiscal.").FontSize(9).FontColor(Colors.Grey.Darken2);

            columna.Item().PaddingTop(40).Row(fila =>
            {
                Firma(fila, "Recibí (cliente)");
                fila.ConstantItem(40);
                Firma(fila, "Entregó");
            });
        });

        pagina.Footer().AlignCenter().Text(t =>
        {
            t.Span("Página ").FontSize(8);
            t.CurrentPageNumber().FontSize(8);
            t.Span(" de ").FontSize(8);
            t.TotalPages().FontSize(8);
        });
    }));

    private static void Dato(ColumnDescriptor columna, string etiqueta, string valor) =>
        columna.Item().PaddingBottom(2).Text(t =>
        {
            t.Span($"{etiqueta}: ");
            t.Span(valor).Bold();
        });

    private static void Resumen(RowDescriptor fila, string etiqueta, string valor, bool resaltado) =>
        fila.RelativeItem().Background(resaltado ? "#FFC72C" : Colors.Grey.Lighten3).Padding(8).Column(c =>
        {
            c.Item().Text(etiqueta).FontSize(8);
            c.Item().Text(valor).FontSize(13).Bold();
        });

    private static void Firma(RowDescriptor fila, string texto) =>
        fila.RelativeItem().Column(c =>
        {
            c.Item().LineHorizontal(0.8f);
            c.Item().AlignCenter().Text(texto).FontSize(9);
        });

    private static string Fecha(DateOnly fecha) => fecha.Year <= 2000 ? "inicio" : fecha.ToString("d 'de' MMMM 'de' yyyy", Espanol);
}
