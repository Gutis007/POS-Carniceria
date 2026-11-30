# Prueba de concepto (paso 12)

| Dato | Valor |
|---|---|
| Identificador | POS-PDC |
| Versión del documento | 1.1 (versión 2 del sistema) |
| Fecha | 2026-11-30 |
| Autor | Enrique Xavier Marin Feliciano |
| Estado | Vigente; falta medir en el equipo de la carnicería |
| Producto de trabajo | Resultados de verificación (rendimiento) (MoProSoft / ISO/IEC 29110; índice en `README.md`) |

Antes del 2026-11-26 el proyecto no estaba en Git; desde esa fecha el historial detallado de cada cambio está en Git (`git log -- <archivo>`).

Objetivo (CLAUDE.md, sección 13): comprobar en un equipo de gama media-baja que la App cumple con:

- **arranque**: Inicio en 30 s o menos (RNF-03);
- **respuesta**: cada acción de Ventas en 1 s o menos (RNF-01); se mide también Reportes;
- **impresión**: el ticket sale bien en la impresora térmica real (Q-34, D-84, D-90).

Los mínimos de procesador, memoria y disco (RNF-19) se fijan con el resultado de esta prueba en el equipo real.

## 1. Qué hay listo

| Pieza | Dónde | Para qué |
|---|---|---|
| App publicada | `dotnet publish src/PosPrincesa.App -c Release -r win-x64 --self-contained true -o <carpeta>` | Corre en Windows 10 u 11 de 64 bits sin instalar .NET. Pesa unos 177 MB. |
| Datos de volumen | `herramientas/PosPrincesa.Medicion` | Crea una carpeta de datos con 2 años de operación (D-93). |
| Guion de medición | `herramientas/medir.ps1` | Abre la App, la maneja sola y anota los tiempos en un CSV. |

Nada de esto se conecta a internet.

## 2. Cómo medir en la computadora de la carnicería

1. En la computadora de desarrollo, publica la App y crea los datos:

   ```powershell
   dotnet publish src/PosPrincesa.App -c Release -r win-x64 --self-contained true -o C:\Prueba\App
   dotnet run --project herramientas/PosPrincesa.Medicion -c Release -- C:\Prueba\Datos
   ```

2. Copia `C:\Prueba` y `herramientas\medir.ps1` a una memoria USB y de ahí a la computadora de la carnicería.
3. **Reinicia** la computadora de la carnicería, para medir el primer arranque en frío.
4. Abre PowerShell y corre (sin tocar el teclado ni el ratón mientras corre):

   ```powershell
   powershell -ExecutionPolicy Bypass -File medir.ps1 -App C:\Prueba\App\PosPrincesa.App.exe -Datos C:\Prueba\Datos
   ```

5. Anota en la tabla de la sección 4 los tiempos y el CSV que queda junto a `medir.ps1`.
6. Para repetir, usa una copia nueva de `C:\Prueba\Datos`: cada corrida cobra una venta y hace el respaldo del día.

Los datos son ficticios (Don Chuy 1234, Ana 1111, Luis 2222). **No** se usan los datos reales del negocio.

## 3. Resultados de referencia (computadora de desarrollo)

> Estos resultados son de la **versión 1** (2026-11-23), cuando un renglón se agregaba escribiendo el producto y la
> cantidad en la pantalla de Ventas. La **versión 2** (D-110) captura con F3 (búsqueda) y la ventana de cantidad, y
> `medir.ps1` ya mide esos pasos. La medición de volumen con la versión 2 está al final de esta sección.

Equipo: Intel Core i5-1135G7 (4 núcleos, 8 hilos), 7.8 GB de RAM, disco SSD, Windows 11. Es de gama **media**, no media-baja: estos números son una referencia, no la prueba.
Datos: 58,296 ventas en 730 días (18 MB). Fecha: 2026-11-23. Cada tiempo incluye de 50 a 100 ms de espera del guion.

| Medición | Meta | 8 hilos | 2 núcleos | 1 núcleo |
|---|---|---|---|---|
| Arranque hasta "Iniciar sesión", primera vez del día (incluye el respaldo automático, D-87) | 30 s | 4.2 s | 3.0 s | 2.8 s |
| Arranque hasta "Iniciar sesión", segunda y tercera vez | 30 s | 2.5 s y 2.2 s | 2.5 s y 2.3 s | 2.4 s y 2.4 s |
| Entrar (PIN) hasta ver Inicio | — | 0.51 s | 0.59 s | 0.53 s |
| Abrir Ventas | 1 s | 0.20 s | 0.20 s | 0.20 s |
| Agregar un renglón (Enter en Cantidad) | 1 s | 0.11 a 0.15 s | 0.13 a 0.15 s | 0.10 a 0.12 s |
| F12 hasta ver la ventana Cobrar | 1 s | 0.17 s | 0.14 s | 0.17 s |
| Cobrar hasta ver "Venta cobrada" (sin impresora) | 1 s | 0.37 s | 0.46 s | 0.45 s |
| F2 hasta ver la ventana Cliente | 1 s | 0.15 s | 0.17 s | 0.15 s |
| Abrir Reportes (semana) | 1 s | 0.40 s | 0.41 s | 0.36 s |
| Reportes: cambiar a Mes | 1 s | 0.58 s | 0.76 s | 0.64 s |
| Reportes: un mes completo (mes anterior) | 1 s | 0.76 s | **0.89 s** | 0.83 s |
| Reportes: pestaña Cortes de caja (mes) | 1 s | 0.43 s | 0.47 s | 0.42 s |

Limitar los núcleos casi no cambia los tiempos: lo que pesa es la velocidad de cada núcleo y del disco, y eso solo se ve en el equipo real.

### Riesgo encontrado

- **Reportes de un mes** con dos años de datos tarda de 0.76 a 0.89 s aquí. En un procesador más lento (por ejemplo un Celeron o un Pentium de hace años) o con disco mecánico, puede pasar de 1 s. RNF-01 habla de la pantalla de Ventas, que va muy sobrada (0.1 a 0.5 s); aun así conviene revisar Reportes si en el equipo real pasa de 1 s.
- El arranque va muy por debajo de los 30 s, pero el primer arranque después de reiniciar la computadora (en frío) solo se puede medir en el equipo real.

### Versión 2: medición de volumen (2026-11-26)

Misma computadora y mismo procedimiento que la versión 1: App publicada autocontenida (commit `61ddd45`), datos de
**58,308 ventas en 730 días** (18 MB) creados con `PosPrincesa.Medicion`, una copia nueva de los datos por corrida y
**sin báscula**. Cada tiempo incluye de 50 a 100 ms de espera del guion.

| Medición | Meta | 8 hilos | 2 núcleos | 1 núcleo |
|---|---|---|---|---|
| Arranque hasta "Iniciar sesión", primera vez del día (incluye el respaldo automático, D-87) | 30 s | 6.6 s | 2.9 s | 2.8 s |
| Arranque hasta "Iniciar sesión", segunda y tercera vez | 30 s | 2.3 s y 2.2 s | 2.6 s y 2.3 s | 2.4 s y 2.4 s |
| Entrar (PIN) hasta ver Inicio | — | 0.58 s | 0.52 s | 0.55 s |
| Abrir Ventas | 1 s | 0.18 s | 0.19 s | 0.18 s |
| F3 hasta ver la búsqueda (con 40 productos) | 1 s | 0.11 a 0.21 s | 0.13 a 0.21 s | 0.11 a 0.29 s |
| Elegir (Enter) hasta ver la ventana de cantidad | 1 s | 0.07 a 0.09 s | 0.09 a 0.11 s | 0.07 a 0.11 s |
| Agregar el renglón (Enter en la ventana de cantidad) | 1 s | 0.06 a 0.09 s | 0.07 a 0.08 s | 0.07 a 0.08 s |
| F12 hasta ver la ventana Cobrar | 1 s | 0.10 s | 0.11 s | 0.10 s |
| Cobrar hasta ver "Venta cobrada" (sin impresora) | 1 s | 0.25 s | 0.35 s | 0.51 s |
| F2 hasta ver la ventana Cliente | 1 s | 0.11 s | 0.13 s | 0.13 s |
| Abrir Reportes (semana) | 1 s | 0.38 s | 0.42 s | 0.39 s |
| Reportes: cambiar a Mes | 1 s | 0.50 s | 0.74 s | 0.49 s |
| Reportes: un mes completo (mes anterior) | 1 s | 0.59 s | 0.76 s | 0.62 s |
| Reportes: pestaña Cortes de caja (mes) | 1 s | 0.42 s | 0.43 s | 0.66 s |

**Todo cumple.** Comparado con la versión 1:

- **Agregar un producto** ahora son tres pasos (F3, elegir y Enter en la ventana de cantidad), cada uno muy por debajo
  de 1 s. Antes era un solo paso de 0.10 a 0.15 s; ahora los tres suman de 0.24 a 0.49 s de respuesta de la App.
- **Reportes de un mes** bajó de 0.76 a 0.89 s a **0.59 a 0.76 s**. La diferencia puede ser del momento en que se midió
  (otros programas abiertos, caché del disco), no de un cambio en el código de Reportes.
- El **primer arranque del día** con 8 hilos tardó 6.6 s: fue la primera vez que se abría esa copia recién publicada y
  hace el respaldo automático. Sigue muy lejos de los 30 s.

Con báscula, la ventana de cantidad lee el peso al abrir (hasta 1.2 s si la báscula no contesta). Eso solo se puede
medir con la báscula real (Q-41).

## 4. Resultados en el equipo de la carnicería

Equipo (marca, modelo, procesador, RAM, disco, versión de Windows): ________________________

| Medición | Meta | Tiempo | ¿Cumple? |
|---|---|---|---|
| Arranque en frío (primera vez después de reiniciar) | 30 s | | |
| Arranque (segunda vez) | 30 s | | |
| Entrar hasta ver Inicio | — | | |
| F3 hasta ver la búsqueda (versión 2) | 1 s | | |
| Agregar un renglón (Enter en la ventana de cantidad) | 1 s | | |
| Ventana de cantidad con la báscula: peso a la vista | 1 s | | |
| Cobrar hasta ver "Venta cobrada" | 1 s | | |
| Reportes: un mes completo | 1 s | | |

## 5. Lista de impresión (Q-34)

Con la impresora térmica conectada por USB y su driver instalado:

1. **Ajustes → Buscar impresora**: la impresora aparece en la lista; elige el ancho de papel (58 u 80 mm).
2. **Imprimir prueba**: revisa que salgan bien los acentos y la ñ ("á é í ó ú ñ ¿? ¡!"), que el texto no se corte a la derecha y que el papel se corte al final.
3. **Venta en efectivo**: el cajón se abre al cobrar (D-90) y el ticket muestra negocio, folio, renglones, total, recibido y cambio.
4. **Venta con tarjeta**: sale el ticket y el cajón **no** se abre.
5. **F9 → Reimprimir**: sale el ticket y el cajón no se abre.
6. **Impresora apagada o sin papel**: al cobrar aparece "La impresora no responde" (03f), la venta queda guardada; "Reintentar imprimir" funciona al encenderla.
7. Mide cuánto tarda en salir el ticket después de "Cobrar": ________ s.

Anota aquí la marca y el modelo para cerrar Q-34: ________________________

Si algo de la lista falla (por ejemplo, los acentos salen como otros signos), anota qué salió para ajustar la tabla de caracteres o el comando del cajón.
