namespace PosPrincesa.Dominio.Reglas;

/// <summary>
/// D-96 y D-108: tamaño de todo lo que se ve en pantalla, en porcentaje. Lo elige el Dueño en Ajustes.
/// Por debajo de 100 % el texto y los botones quedan bajo los mínimos de la sección 9 de CLAUDE.md
/// (16 px, 14 px y 44 px); el usuario lo aceptó a cambio de que quepa más en la pantalla.
/// No hay barras de desplazamiento (D-107): solo se ofrecen los tamaños con los que las pantallas caben en el monitor.
/// </summary>
public static class EscalaInterfaz
{
    public const int Minima = 70;

    public const int Maxima = 200;

    // PENDIENTE-CONFIRMAR (Q-39): el usuario pidió "reducir un poco"; 90 % es la propuesta.
    public const int Predeterminada = 90;

    /// <summary>
    /// D-108: espacio que necesitan las pantallas sin escalar para no encimarse. Las pantallas caben en 1280 de ancho
    /// (con menos, la lista de Cuentas por cobrar de Inicio corta el ticket), pero el menú superior con
    /// "Dueño: Don Chuy · Turno desde 08:00" necesita unos 1330; se deja 1340.
    /// </summary>
    public const double AnchoNecesario = 1340;

    public const double AltoNecesario = 700;

    /// <summary>De 5 en 5 cerca de 100 % y en pasos más grandes después.</summary>
    public static IReadOnlyList<int> Opciones { get; } = [70, 75, 80, 85, 90, 95, 100, 105, 110, 125, 150, 175, 200];

    public static bool EsValida(int porcentaje) => Opciones.Contains(porcentaje);

    /// <summary>D-108: con este tamaño, ¿las pantallas caben en un monitor de ese ancho y alto (en unidades de Windows)?</summary>
    public static bool Cabe(int porcentaje, double anchoPantalla, double altoPantalla) =>
        anchoPantalla * 100 / porcentaje >= AnchoNecesario && altoPantalla * 100 / porcentaje >= AltoNecesario;

    /// <summary>D-108: los tamaños que se ofrecen en ese monitor. El más chico siempre se ofrece.</summary>
    public static IReadOnlyList<int> QueCaben(double anchoPantalla, double altoPantalla)
    {
        var caben = Opciones.Where(p => Cabe(p, anchoPantalla, altoPantalla)).ToList();
        return caben.Count > 0 ? caben : [Minima];
    }

    /// <summary>
    /// D-108: el tamaño que se usa al abrir. Si el guardado no cabe en este monitor (por ejemplo, se eligió 150 % en
    /// uno grande y ahora se abre en uno chico), se usa el más grande que sí cabe, sin cambiar lo guardado.
    /// </summary>
    public static int ParaPantalla(int guardado, double anchoPantalla, double altoPantalla)
    {
        var elegido = EsValida(guardado) ? guardado : Predeterminada;
        var caben = QueCaben(anchoPantalla, altoPantalla);
        return caben.Contains(elegido) ? elegido : caben.Where(p => p <= elegido).DefaultIfEmpty(caben[0]).Max();
    }
}
