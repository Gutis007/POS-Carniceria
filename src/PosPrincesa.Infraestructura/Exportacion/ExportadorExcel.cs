using ClosedXML.Excel;
using PosPrincesa.Aplicacion.Puertos;
using PosPrincesa.Dominio.Errores;

namespace PosPrincesa.Infraestructura.Exportacion;

/// <summary>
/// RF-63: reportes a Excel con ClosedXML 0.105.1, licencia MIT (D-80). Una hoja por tabla, encabezados
/// en negritas y los montos con formato de pesos. Trabaja sin conexión: no envía datos.
/// </summary>
public sealed partial class Exportador
{
    private const string FormatoPesos = "$#,##0.00";

    public Task<Resultado> ReporteExcelAsync(string titulo, IReadOnlyList<TablaReporte> tablas, string ruta, CancellationToken cancelacion = default) =>
        Task.Run(() =>
        {
            try
            {
                using var libro = new XLWorkbook();
                var usados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var tabla in tablas)
                {
                    var hoja = libro.Worksheets.Add(NombreHoja(tabla.Titulo, usados));
                    hoja.Cell(1, 1).Value = titulo;
                    hoja.Cell(1, 1).Style.Font.Bold = true;
                    hoja.Cell(1, 1).Style.Font.FontSize = 14;
                    hoja.Cell(2, 1).Value = tabla.Titulo;

                    for (var c = 0; c < tabla.Columnas.Count; c++)
                    {
                        var celda = hoja.Cell(4, c + 1);
                        celda.Value = tabla.Columnas[c];
                        celda.Style.Font.Bold = true;
                        celda.Style.Fill.BackgroundColor = XLColor.FromHtml("#FFC72C");
                    }

                    for (var f = 0; f < tabla.Filas.Count; f++)
                    {
                        for (var c = 0; c < tabla.Filas[f].Count; c++)
                        {
                            var celda = hoja.Cell(5 + f, c + 1);
                            switch (tabla.Filas[f][c])
                            {
                                case decimal monto:
                                    celda.Value = monto;
                                    celda.Style.NumberFormat.Format = tabla.Columnas[c] == "%" ? "0.0" : FormatoPesos;
                                    break;
                                case int entero:
                                    celda.Value = entero;
                                    break;
                                case null:
                                    break;
                                case var otro:
                                    celda.Value = otro.ToString();
                                    break;
                            }
                        }
                    }

                    hoja.Columns().AdjustToContents();
                }

                libro.SaveAs(ruta);
                return Resultado.Exito();
            }
            catch (IOException error)
            {
                return Resultado.Falla("excel.archivo", $"No se pudo guardar el archivo de Excel. Revisa que no esté abierto en otro programa. ({error.Message})");
            }
            catch (UnauthorizedAccessException)
            {
                return Resultado.Falla("excel.permiso", "No se puede guardar en esa carpeta. Elige otra, por ejemplo Documentos.");
            }
        }, cancelacion);

    // Excel acepta hasta 31 caracteres sin : \ / ? * [ ] y sin nombres repetidos.
    private static string NombreHoja(string titulo, HashSet<string> usados)
    {
        var limpio = new string(titulo.Where(c => c is not (':' or '\\' or '/' or '?' or '*' or '[' or ']')).ToArray()).Trim();
        if (limpio.Length == 0)
        {
            limpio = "Hoja";
        }

        limpio = limpio.Length > 31 ? limpio[..31] : limpio;
        var nombre = limpio;
        for (var n = 2; !usados.Add(nombre); n++)
        {
            var sufijo = $" {n}";
            nombre = (limpio.Length + sufijo.Length > 31 ? limpio[..(31 - sufijo.Length)] : limpio) + sufijo;
        }

        return nombre;
    }
}
