using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace PosPrincesa.App.Convertidores;

/// <summary>true → Visible. Con ConverterParameter="Invertir", false → Visible.</summary>
public sealed class BoolAVisibilidad : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var visible = value is true;
        if (parameter is "Invertir")
        {
            visible = !visible;
        }

        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>null o texto vacío → Collapsed; cualquier otra cosa → Visible.</summary>
public sealed class NuloAVisibilidad : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is null || value is string { Length: 0 } ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Un conteo mayor que 0 → true (o Visible si el destino es Visibility). Con
/// ConverterParameter="Invertir", el conteo 0 es el que se muestra.
/// </summary>
public sealed class HayElementos : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var hay = value is int conteo && conteo > 0;
        if (parameter is "Invertir")
        {
            hay = !hay;
        }

        return targetType == typeof(Visibility) ? (hay ? Visibility.Visible : Visibility.Collapsed) : hay;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Un número N → GridLength de N estrellas. La tabla del Catálogo le da a cada tipo de cliente el mismo
/// ancho que al precio normal, así que el bloque de precios por tipo crece con el número de tipos.
/// </summary>
public sealed class CuentaAEstrellas : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        new GridLength(value is int n && n > 0 ? n : 1, GridUnitType.Star);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
