# CLAUDE.md — POS para Carnicería Princesa

Instrucciones para Claude Code en este repositorio. Léelas completas antes de escribir código.

## 1. Qué es el proyecto

Aplicación de escritorio para Windows que funciona sin internet. Es un punto de venta para una carnicería pequeña de Colima (dueño: "Don Chuy"; cajeros: Ana, Luis). Cubre:

- ventas por producto (kilo o pieza) con precio según el tipo de cliente;
- pedidos, crédito y abonos de clientes de negocio (taquerías, fondas);
- apertura y corte de caja por turno;
- gastos;
- reportes;
- bitácora y respaldo.

**No** controla inventario ni factura (CFDI). Ver la sección 14.

- **Versión 2** (desde el 2026-11-26, rama `2.0`, D-112): agrega la báscula por puerto serie, el código de barras para cualquier producto y la nueva captura de Ventas (código, búsqueda y ventana de cantidad).
- Idioma del proyecto: **español** (código, interfaz, comentarios, commits y documentación).
- Autor: Enrique Xavier Marin Feliciano. Es un proyecto personal.

### Fuentes de verdad (en este orden)

1. **Este archivo.** Concentra las decisiones vigentes.
2. `docs/SRS_POS_Carniceria_Princesa_v1.4.docx`: requisitos con identificadores RF, RNF, RN, HU y PA.
3. `docs/requisitos.md`: lista resumida de RF, RNF y RN para consultar rápido.
4. `docs/pantallas.md`: las 46 pantallas del prototipo en Figma, con su vista WPF de destino.
5. Prototipo en Figma: https://www.figma.com/design/WGRT4WDsTOyEHqn03pDAzU. Usa datos ficticios. Es la referencia visual vigente.
6. Diagrama de clases UML en Lucidchart: https://lucid.app/lucidchart/637eecd4-2e7d-4d35-b10d-953c0c2dbfad/edit (última página).

Si encuentras una contradicción entre fuentes, **no la resuelvas en silencio**. Señálala y pregunta.

### Estado del proyecto

- El SRS v1.4 está **sin validar en campo**: no se ha entrevistado al carnicero real (puerta G1 pendiente). Las reglas pueden cambiar.
- Escribe el código para que cambiar una regla de negocio toque un solo lugar del dominio.

---

## 2. Stack técnico

| Pieza | Elección | Nota |
|---|---|---|
| Lenguaje y runtime | C# sobre **.NET 10 (LTS)** | `net10.0-windows` en la App; `net10.0` en las demás capas |
| Interfaz | **WPF** con patrón **MVVM** | Solo Windows 10 o superior (RNF, PA-11) |
| MVVM | `CommunityToolkit.Mvvm` | `ObservableObject`, `[ObservableProperty]`, `[RelayCommand]` |
| Inyección de dependencias | `Microsoft.Extensions.Hosting` | Contenedor único, construido al arrancar en `App.xaml.cs` |
| Datos | **EF Core + SQLite** (`Microsoft.EntityFrameworkCore.Sqlite`) | Un archivo local; una sola computadora por negocio |
| Pruebas | **xUnit** | Sin bibliotecas de aserciones de pago |
| Exportar a Excel | ClosedXML 0.105.1 (Infraestructura) | Licencia MIT verificada (D-80); sin llamadas de red. No subir SixLabors.Fonts a 2.x |
| Exportar a PDF | QuestPDF 2026.9.1 (Infraestructura) | Licencia Community verificada (D-62): negocio con ingresos menores a USD 1 M; sin llamadas de red |
| Lector de código de barras | USB en modo teclado, sin biblioteca (`DetectorEscaner`, D-100) | Cualquier producto (D-109); en Ventas, Pedidos y Catálogo |
| Báscula | Puerto serie con su propio protocolo, `System.IO.Ports` 10.0.15 (Infraestructura) | Licencia MIT; sin llamadas de red. Puerto, velocidad y comando en Ajustes (D-111) |
| Impresión de ticket | Detrás de `IImpresoraTickets` | Impresora térmica USB con ESC/POS (D-71), **sin biblioteca**: comandos propios por la cola de Windows en modo RAW (D-84) |
| Fuente | Atkinson Hyperlegible, incluida con la app | SIL OFL 1.1, verificada (D-10); `Recursos/Fuentes/OFL.txt` |

Reglas de dependencias:

- No agregues paquetes NuGet sin preguntar.
- Prefiere lo que ya trae .NET, por ejemplo `Rfc2898DeriveBytes.Pbkdf2` para los PIN y `System.Text.Json`.

---

## 3. Comandos

Compilar la App requiere Windows con el SDK de .NET 10. Las capas Dominio y Aplicación compilan y se prueban en cualquier sistema operativo.

```bash
dotnet restore
dotnet build PosPrincesa.sln
dotnet test                                     # todas las pruebas
dotnet test tests/PosPrincesa.Dominio.Tests     # solo reglas de negocio
dotnet run --project src/PosPrincesa.App

# Migraciones (herramienta local fijada en dotnet-tools.json, D-23)
dotnet tool restore
dotnet ef migrations add <Nombre> -p src/PosPrincesa.Infraestructura -s src/PosPrincesa.App
dotnet ef database update -p src/PosPrincesa.Infraestructura -s src/PosPrincesa.App
```

Antes de dar por terminada una tarea: `dotnet build` sin advertencias y `dotnet test` en verde.

---

## 4. Estructura de la solución

```
PosPrincesa.sln
CLAUDE.md
docs/
  README.md                     ← índice de documentos y su estado (MoProSoft / ISO/IEC 29110)
  SRS_POS_Carniceria_Princesa_v1.4.docx
  requisitos.md
  pantallas.md
  decisiones.md                 ← bitácora de decisiones técnicas (créala y mantenla)
  plan-de-pruebas.md            ← estrategia, matriz de trazabilidad y reporte de pruebas (MoProSoft / ISO/IEC 29110)
  pendientes.md                 ← preguntas abiertas (Q-xx)
  diseno-de-software.docx       ← arquitectura, componentes, datos y flujos
  guia-de-operacion.docx        ← instalación, configuración, respaldos y problemas comunes
  prueba-de-concepto.md         ← mediciones de arranque y respuesta (paso 12)
src/
  PosPrincesa.Dominio/          ← sin dependencias externas
    Entidades/                  Venta, RenglonVenta, Pedido, Cliente, Producto, ...
    Enumeraciones/              Rol, UnidadVenta, FormaPago, EstadoVenta, ...
    Reglas/                     CalculadoraPrecio, PoliticaDescuento, CalculadoraCorte,
                                AplicadorAbonos, ClasificadorCuenta, ClasificadorPedido,
                                ValidadorCantidad, ...
    Valores/                    Dinero, Cantidad, Folio, Porcentaje (tipos de valor)
    Errores/                    ErrorDeDominio y resultados de validación
  PosPrincesa.Aplicacion/       ← casos de uso; depende solo de Dominio
    Servicios/                  VentaService, CajaService, CuentasService, PedidoService,
                                GastoService, CatalogoService, ClienteService,
                                ReportesService, UsuarioService, RespaldoService, BitacoraService
    Puertos/                    IRepositorio..., IUnidadDeTrabajo, IReloj, IImpresoraTickets,
                                IFuentePeso, IExportador, IAlmacenRespaldos, ISesionActual
    Dtos/
  PosPrincesa.Infraestructura/  ← EF Core, SQLite, impresión, respaldo, exportación
    Datos/                      PosDbContext, Configuraciones/, Migraciones/, Semilla/
    Impresion/                  implementación de IImpresoraTickets
    Respaldo/
    Exportacion/
    Peso/                       FuentePesoSerial, InterpreteBascula y PuertoSerialWindows (v2, D-111)
  PosPrincesa.App/              ← WPF; depende de Aplicacion (e Infraestructura solo para DI)
    App.xaml(.cs)               arranque, contenedor DI, tema
    Recursos/                   Tokens.xaml, Estilos.xaml, Fuentes/, Iconos/
    Vistas/                     *View.xaml y *Dialog.xaml (ver docs/pantallas.md)
    VistasModelo/               *ViewModel.cs
    Navegacion/                 servicio de navegación y diálogos
    Convertidores/
herramientas/
  PosPrincesa.Medicion/         ← paso 12: genera datos de volumen (no es parte de la App)
  medir.ps1                     ← mide arranque y respuesta (docs/prueba-de-concepto.md)
tests/
  PosPrincesa.Dominio.Tests/
  PosPrincesa.Aplicacion.Tests/
  PosPrincesa.Infraestructura.Tests/   (SQLite en memoria)
```

### Reglas de capas (obligatorias)

- **Dominio** no referencia EF Core, WPF ni nada de infraestructura.
- **Aplicación** solo conoce el Dominio y sus propias interfaces (puertos).
- **App (WPF)** no contiene reglas de negocio: los ViewModels llaman servicios de Aplicación.
- Los ViewModels nunca calculan precios, descuentos, saldos ni el efectivo esperado (RNF de capas).
- La fecha y hora actuales se obtienen siempre de `IReloj`, nunca de `DateTime.Now` en el dominio. Así las pruebas controlan el tiempo.
- La cantidad (peso) se obtiene de `IFuentePeso`. En la versión 2 es una báscula por puerto serie (D-111); sin báscula configurada, la cantidad se escribe.

---

## 5. Modelo de dominio

Basado en el diagrama de clases de Lucidchart, con los cambios del SRS v1.4 y del prototipo.

| Entidad | Datos clave | Notas |
|---|---|---|
| `Usuario` | Nombre, Rol (Dueño/Cajero), HashPin, Activo | PIN de 4 dígitos con hash (PBKDF2), nunca en texto |
| `TurnoCaja` | Usuario, Apertura (UTC), FondoInicial, Cierre, EfectivoContado, Diferencia, Motivo | Un solo turno abierto a la vez en la caja (D-33) |
| `MovimientoEfectivo` | Turno, Tipo (RetiroDueño / OtroIngreso), Monto, Motivo, Usuario | Solo el Dueño. **No** es un gasto (RN-14) |
| `Categoria` | Nombre, Orden | Producto pertenece a una sola (RN-21) |
| `Producto` | Nombre, Categoria, Unidad (Kilo/Pieza), PrecioNormal, Favorito, Activo, CodigoBarras | Antes se llamaba "Corte" |
| `HistorialPrecio` | Producto, Anterior, Nuevo, Usuario, Fecha | Cada cambio de precio |
| `TipoCliente` | Nombre, ModoPrecio (ListaPropia/Porcentaje), Porcentaje | Mostrador, Taquería, Fondita, Cocina de eventos |
| `PrecioLista` | TipoCliente, Producto, Precio | Solo si el modo es ListaPropia |
| `Cliente` | Nombre, TipoCliente, Teléfono, Nota, LimiteCredito, PlazoDias, Activo, SaldoAFavor, FechaBaja, BajaPor, MotivoBaja | Baja = Activo falso (RN-20). SaldoAFavor (D-11) y los datos de la baja (D-58) son **nuevos**: no están en el diagrama de clases |
| `PrecioEspecial` | Cliente, Producto, Precio | Gana sobre la lista (RN-01) |
| `Venta` | Folio T-0000, Cliente o TipoCliente, Turno, Usuario, Estado, Descuento, FormaPago, Pedido? | Estados: EnCaptura → Cobrada → Cancelada |
| `RenglonVenta` | Producto, Cantidad, PrecioUnitario, Importe, PrecioManual | El precio se guarda en el renglón |
| `Pago` | Venta o Abono, FormaPago, Monto, RecibidoEfectivo, Cambio | |
| `Abono` | Folio A-0000, Cliente, Monto, FormaPago, Usuario, Turno, Aplicaciones | Se reparte por ticket (RN-18). Folio: **nuevo** (D-61) |
| `CuentaPorCobrar` | Venta a crédito, Saldo, Vencimiento | Vencimiento = fecha de la venta + plazo (RN-09) |
| `Pedido` | Folio P-0000, Cliente, Entrega, Nota, Estado | Estados: Pendiente → Surtido / Cancelado (con motivo) |
| `RenglonPedido` | Producto, Cantidad, PrecioFijado | Precio fijado al capturar (RN-19) |
| `CategoriaGasto` | Nombre, Activa | Editables |
| `Gasto` | Categoria, Monto, FormaPago, Proveedor, Comprobante, Nota, Usuario, Turno | |
| `GastoRecurrente` | Nombre, Categoria, Monto, Aproximado, Frecuencia, Dia, AvisarDiasAntes, FormaPagoHabitual, Proveedor | **Nuevo**: no está en el diagrama de clases. Dia: de la semana (semanal), 15 y último (quincenal) o del mes (mensual) (D-70) |
| `Bitacora` | Fecha, Usuario, Accion, Detalle, Autorizo | **Solo agregar**: sin editar ni borrar |
| `Configuracion` | NombreNegocio, Logo, LimiteDescuento (10 %), UmbralPorVencer (3), MaxKgRenglon (100), Ticket (encabezado, pie y acomodo, D-115), MontosRapidos de Abrir caja (D-43), PlantillaUsada (D-45), TipoClientePredeterminado (Mostrador, D-51), EscalaInterfaz (90 %, D-96) | Una sola fila |
| `ContadorFolio` | Serie (T/P/A), Ultimo | Se incrementa en la misma transacción |

### Tipos de valor

- `Dinero`: `decimal`, 2 decimales, redondeo comercial: `MidpointRounding.AwayFromZero`.
- `Cantidad`: `decimal`, 3 decimales en kilos y entero en piezas.
- **Nunca** uses `double` ni `float` para dinero o cantidades (RNF de aritmética decimal).
- Persistencia recomendada: guardar el dinero como `long` en centavos y la cantidad como `long` en milésimas, con `ValueConverter` de EF Core. Así se evitan las limitaciones de `decimal` en SQLite. Registra esta decisión en `docs/decisiones.md` antes de implementarla.

---

## 6. Reglas de negocio

Cada regla vive en `Dominio/Reglas` y tiene pruebas. Cita el identificador en un comentario de una línea, por ejemplo `// RN-01`.

| RN | Regla |
|---|---|
| RN-01 | Precio por unidad = precio especial del cliente → si no hay, lista o porcentaje de su tipo de cliente → si no hay, precio normal. |
| RN-02 | Importe = cantidad × precio, con redondeo comercial al centavo. |
| RN-03 | Total = suma de importes − descuento. |
| RN-04 | Un descuento mayor que el límite (10 % por defecto) requiere el PIN del Dueño y queda en la bitácora. |
| RN-05 | Una venta a crédito exige un cliente registrado y activo. |
| RN-06 | Una venta cobrada no se borra: solo pasa a Cancelada, con motivo y autorización del Dueño. |
| RN-07 | Los folios T-0000 (ventas), P-0000 (pedidos) y A-0000 (abonos, D-61) son consecutivos, únicos y no se reutilizan. |
| RN-08 | Pedido pendiente: Atrasado si su entrega ya pasó, Hoy si es hoy, Próximo si es después. |
| RN-09 | Cuenta: Vencida si pasó el vencimiento; Por vencer si faltan menos días que el umbral (3), es decir 2, 1 o 0 (D-12); Al corriente en otro caso. |
| RN-10 | Efectivo esperado = fondo + ventas en efectivo + abonos en efectivo + otros ingresos − gastos en efectivo − retiros. Diferencia = contado − esperado. |
| RN-11 | Una venta a crédito cuenta como ingreso cuando se abona, no cuando se vende. Ingresos = ventas cobradas de contado + abonos; los otros ingresos no cuentan (D-13). |
| RN-12 | La cantidad es mayor que 0. En kilos: hasta 3 decimales y no más del máximo (100 kg). En piezas: número entero. |
| RN-13 | No hay inventario: los kilos y las piezas son solo estadística. |
| RN-14 | Los retiros del dueño no son gastos. |
| RN-15 | Utilidad aproximada = ingresos − gastos. Se muestra con la leyenda de que no sustituye a la contabilidad. |
| RN-16 | El buscador de Inicio ignora mayúsculas y acentos y acepta coincidencias parciales: "121" encuentra "T-0121". |
| RN-17 | El Cajero solo abre y cierra su propio turno y no ve turnos anteriores. |
| RN-18 | Un abono se aplica primero al ticket con saldo más antiguo; lo que sobra pasa al siguiente. Si sobra después del último, queda como saldo a favor para la siguiente venta a crédito (D-11). |
| RN-19 | El precio de cada renglón de un pedido se fija al capturarlo y se respeta al surtir. |
| RN-20 | Un cliente solo se da de baja con saldo $0.00 y sin pedidos pendientes. Conserva su historial. |
| RN-21 | Cada producto pertenece a una sola categoría. Una categoría con productos no se borra. |
| RN-22 | Solo el Dueño cambia el límite de crédito, el plazo y los precios especiales. |

### Reglas que agregó el prototipo y **aún no confirma el usuario**

Impleméntalas y márcalas con `// PENDIENTE-CONFIRMAR (P-xx)`. Ponles una prueba con el mismo nombre para encontrarlas y cambiarlas fácilmente.

| ID | Regla provisional |
|---|---|
| P-01 | Al editar un pedido, un renglón nuevo usa el precio vigente del día. Los existentes conservan su precio. |
| P-02 | Al surtir un pedido se puede ajustar la cantidad; el precio por unidad sigue siendo el del pedido. |
| P-03 | El ajuste de precios por porcentaje solo cambia el precio normal. Los tipos en porcentaje se recalculan solos; las listas propias y los precios especiales no cambian. |
| P-04 | Un cambio en un tipo de cliente aplica solo a ventas nuevas. |
| P-05 | Un gasto recurrente no se registra solo: se confirma al pagarlo, con el monto real. |
| P-06 | Restablecer el PIN de otro usuario pide el PIN del Dueño. |
| P-07 | No se puede desactivar a un usuario con turno abierto. |
| P-08 | Antes de restaurar un respaldo se guarda una copia de lo actual. |
| P-09 | Si la impresora falla, la venta queda guardada y el ticket se reimprime después (F9). |
| P-10 | Si el efectivo contado no coincide con el esperado, el turno no se cierra sin escribir qué pasó (D-25). |
| P-11 | En el acomodo del ticket (D-115), el folio, los productos con su importe y el TOTAL siempre se imprimen: no se pueden ocultar. |

---

## 7. Permisos

Se validan en la capa de **Aplicación**, no solo ocultando botones (RNF de permisos).

| Función | Dueño | Cajero |
|---|---|---|
| Abrir caja al iniciar sesión y hacer el corte de su turno | Sí | Sí |
| Hacer el corte del turno que otra persona dejó abierto, o entrar sin vender mientras siga abierto (D-38) | Sí | No |
| Vender, cobrar, abonar, crear, editar y cancelar pedidos | Sí | Sí |
| Alta y edición de clientes (nombre, tipo, teléfono, nota) | Sí | Sí |
| Límite de crédito, plazo y precios especiales | Sí | Solo consulta |
| Dar de baja o reactivar clientes | Sí | No |
| Registrar gastos | Sí | Sí |
| Gastos recurrentes (crearlos y pagarlos, D-74), categorías de gasto (D-75), retiros y otros ingresos | Sí | No |
| Descuento mayor que el límite, cancelar venta cobrada, cancelar venta sin cobrar con productos (D-50), precio manual, crédito sobre el límite | Con su PIN | Requiere el PIN del Dueño |
| Catálogo, categorías, tipos de cliente y precios | Sí | Solo consulta |
| Asignar, cambiar o quitar el código de barras de un producto (D-100, D-109) | Sí | Sí |
| Configurar y probar la báscula (D-111) | Sí | No (sí pesa al vender) |
| Reportes, bitácora, ajustes, usuarios, respaldo y restauración | Sí | No |
| Ver turnos anteriores | Sí | No |

La autorización del Dueño se pide con una ventana de PIN (`AutorizacionDialog`). La concede o la niega, y en ambos casos se registra en la bitácora quién la pidió y quién respondió.

---

## 8. Bitácora (qué se registra)

Inicio de sesión, apertura y corte de caja, venta cobrada, cancelación (también de una venta sin cobrar, D-50), descuento (autorizado o rechazado), precio manual, cambio de precio, alta, edición, baja o reactivación de clientes, cambio de límite o plazo, precio especial, pedido creado, editado o cancelado, abono (D-59), gasto, retiro u otro ingreso, usuario creado, desactivado o con PIN restablecido, respaldo, restauración, fallas de impresión, cambios en las categorías de gasto, códigos de barras (D-100) y cambios de Ajustes con su valor anterior y nuevo (D-91). La reactivación de usuarios y el cambio del propio PIN no se registran (D-91).

Implementa un único `BitacoraService.Registrar(...)`, llamado desde los servicios de Aplicación, y nunca expongas métodos para editar o borrar.

---

## 9. Interfaz (WPF)

- **Distribución:** menú superior fijo en este orden: Inicio, Ventas, Clientes, Gastos, Corte, Reportes, Catálogo, Ajustes. A la derecha va el usuario y el turno.
- **Inicio** muestra solo dos listas y el buscador. Las estadísticas van **únicamente** en Reportes.
- **Ventas:**
  - Campo **Código de barras** y botón **[Buscar producto…]** (F3) (D-110). Escanear un producto por pieza agrega 1; uno por kilo abre la ventana de cantidad.
  - La búsqueda es una ventana con las pestañas por categoría (★ Favoritos primero) y tres columnas: nombre, categoría y precio del cliente de la venta (RN-01).
  - Al elegir un producto se abre la **ventana de cantidad** con el importe estimado; por kilo toma el peso de la báscula (D-111).
  - Tabla de renglones.
  - Panel derecho con cliente y lista de precios, totales, forma de pago, Cobrar y Cancelar venta.
- **Teclado primero:** se debe poder registrar una venta de 3 renglones sin ratón. Atajos visibles: F1 Nueva venta, F2 Cliente, F3 Buscar producto, F4 Buscar (Inicio), F5 Descuento, F9 Tickets del turno (reimprimir o cancelar una venta cobrada, D-55), F12 Cobrar, Supr Quitar renglón, + y − una pieza más o menos en el renglón elegido (D-101), F2 pesar otra vez en la ventana de cantidad (D-111), Enter Agregar o Confirmar (sobre un renglón de la tabla: corregirlo, D-54), Esc Cancelar o Volver. Cada atajo tiene además un botón equivalente.
- **Tamaños:** texto base 16 px, mínimo 14 px, botones de 44 px de alto como mínimo, cifras con números de ancho fijo.
- **Escala y ventana (D-96):** los tamaños anteriores son al 100 %. El Dueño elige en Ajustes un tamaño de 70 a 200 % (70, 75, 80, 85, 90, 95, 100, 105, 110, 125, 150, 175 y 200), pero solo se ofrecen los que caben en el monitor sin barras de desplazamiento: las pantallas necesitan 1340 × 700 sin escalar (D-108). En 1366 × 768 llega a 100 %; en 1920 × 1080, a 125 %. Viene en 90 % (Q-39). Nunca hay barras de desplazamiento en la ventana principal (D-107). La App abre en pantalla completa sin bordes y F11 cambia entre pantalla completa y ventana.
- **Estados:** siempre con texto o icono además del color (Vencida, Por vencer, Al corriente, Atrasado, Hoy, Próximo).
- **Logo de fondo** en todas las pantallas, al 37 % de opacidad, sin recibir clics (`IsHitTestVisible="False"`). Las tarjetas encima son blancas al 78 % de opacidad.
- **Lenguaje cotidiano**, sin términos contables. Los mensajes de error dicen qué pasó y qué hacer. Ejemplo: "125 kg pasa el máximo de 100 kg por renglón. ¿Quisiste escribir 1.250 kg?".

### Tokens de color (`Recursos/Tokens.xaml`)

Las vistas usan **solo nombres de rol**, nunca valores hexadecimales directos.

```xml
<Color x:Key="RojoMenu">#B3141B</Color>      <Color x:Key="RojoOscuro">#8A0F15</Color>
<Color x:Key="RojoClaro">#FDECEA</Color>     <Color x:Key="Amarillo">#FFC72C</Color>
<Color x:Key="Crema">#FFF6D6</Color>         <Color x:Key="Negro">#1A1A1A</Color>
<Color x:Key="GrisFondo">#F3F3F3</Color>     <Color x:Key="GrisMedio">#595959</Color>
<Color x:Key="Borde">#D6D6D6</Color>         <Color x:Key="Carbon">#33343A</Color>
<!-- Brushes de rol: FondoApp, Menu, MenuActivo, AccionPrincipal, Resalte, TextoPrincipal,
     TextoSecundario, Alerta, AlertaFondo, FilaAlterna, Superficie (blanco 78 %) -->
```

Reglas de uso:

- El amarillo es siempre relleno con texto negro; nunca texto amarillo sobre blanco.
- En gráficas, los ingresos van en rojo y los egresos en carbón.

### Pantallas

La lista completa, con su nodo de Figma y la vista WPF de destino, está en `docs/pantallas.md`.

- Para ver una pantalla: `https://www.figma.com/design/WGRT4WDsTOyEHqn03pDAzU?node-id=<id con guion>`.
- Las ventanas modales se implementan como `*Dialog` con fondo oscurecido.

---

## 10. Datos y respaldo

- Archivo de datos: `%LOCALAPPDATA%\PosPrincesa\datos.db`.
- Activa el modo WAL de SQLite y guarda cada venta cobrada en su propia transacción, de inmediato (RF-25). Ninguna venta cobrada se pierde si se va la luz.
- Todas las fechas se guardan en **UTC** y se muestran en hora local (`America/Mexico_City`).
- Cada folio se genera dentro de la misma transacción que la venta, el pedido o el abono.
- Al surtir un pedido, la venta y el pedido marcado como Surtido se guardan en una sola transacción (`IUnidadDeTrabajo.EnTransaccionAsync`, D-66).
- **Migraciones:** antes de aplicar una migración al arrancar, haz un respaldo automático (RNF de migración).
- **Respaldo:** automático local diario al abrir la App y otro al terminar cada corte, sin borrar ninguno (D-87, D-99); manual en la carpeta que elija el Dueño (memoria USB o disco, D-88) y restauración desde un archivo. Usa la API de respaldo de SQLite (`SqliteConnection.BackupDatabase`) y nunca copies el archivo con la base abierta.
- **Semilla base** (siempre, D-20):
  - tipos de cliente Mostrador, Taquería, Fondita y Cocina de eventos, con lista propia vacía (precio normal);
  - las nueve categorías de gasto;
  - el usuario Dueño, que escribe su nombre y fija su PIN la primera vez (D-44);
  - la configuración y los contadores de folio.
- **Plantilla de catálogo** (RF-08, opcional: el Dueño la elige en su primer ingreso, D-21):
  - categorías Res, Cerdo, Pollo, Salchichonería y Empaquetados;
  - bistec, chamorro, espinazo, pata, cecina, vísceras, molida y salchicha de pavo 500 g, **sin precio y desactivados**.

---

## 11. Pruebas

- **Toda regla RN-xx y P-xx tiene pruebas unitarias** en `PosPrincesa.Dominio.Tests`, con nombres que digan la regla. Ejemplo: `RN01_PrecioEspecial_GanaSobreListaDelTipo`.
- Casos obligatorios:
  - redondeo de importes (por ejemplo 0.333 kg × $175.00);
  - límites de cantidad (0, 100.000, 100.001, y decimales en piezas);
  - el descuento justo en el límite (10 %) y uno arriba (10.01 %);
  - abonos repartidos en varios tickets;
  - el efectivo esperado con todos los movimientos;
  - la clasificación por fechas, con `IReloj` falso.
- Los servicios de Aplicación se prueban con SQLite en memoria; no uses mocks del DbContext.
- Mantén `docs/plan-de-pruebas.md`: al terminar una tarea agrega una fila al reporte de ejecución y actualiza la matriz y las brechas.
- Usa los datos del prototipo como casos de prueba. Por ejemplo, la venta T-0123 de Taquería con 6 renglones da $883.25 y, pagando $1,000.00, el cambio es $116.75. Así lo que muestran las pantallas y lo que calcula el sistema coinciden.

---

## 12. Convenciones de código

- Identificadores en español **sin acentos ni ñ**: `Anio`, `Dueno`, `CalcularImporte`. Los textos visibles sí llevan acentos y ñ.
- `Nullable` habilitado, `TreatWarningsAsErrors` en todos los proyectos, namespaces de archivo (`namespace X;`).
- Sufijos: `*Service`, `*ViewModel`, `*View`, `*Dialog`, `I*` para interfaces.
- Usa async con EF Core y no bloquees el hilo de la interfaz: el RNF exige respuesta en menos de 1 s.
- Las validaciones del dominio devuelven un resultado con mensajes en lenguaje cotidiano. Las excepciones se reservan para errores de programación.
- No escribas comentarios que repitan el código. Sí comenta el *porqué* y la regla que se aplica (`// RN-18`).
- Commits pequeños, en español y en imperativo: "Agrega cálculo de efectivo esperado (RN-10)".

---

## 13. Orden de construcción sugerido

1. **Esqueleto:** la solución con los cuatro proyectos y las pruebas, DI, `Tokens.xaml`, la fuente, el menú, la navegación y el logo de fondo.
2. **Dominio y reglas:** entidades, tipos de valor y todas las RN y P-xx con sus pruebas, sin interfaz.
3. **Datos:** `PosDbContext`, configuraciones, la primera migración, la semilla, los folios y la bitácora.
4. **Acceso y caja:** inicio de sesión con PIN, la ventana Abrir caja y la pantalla Corte (RF-01 a RF-03, RF-39 y RF-40).
5. **Catálogo:** productos, categorías, tipos de cliente, precios e historial.
6. **Ventas:** captura, pestañas, descuentos con autorización, cobro en efectivo, crédito, ticket y cancelación.
7. **Clientes y cuentas por cobrar:** CRUD, baja, precios especiales, abonos y estado de cuenta.
8. **Pedidos:** alta, edición, cancelación, Surtir hacia Ventas e Inicio con su buscador.
9. **Gastos:** gastos, recurrentes, retiros y otros ingresos.
10. **Reportes:** las cinco pestañas y la exportación.
11. **Ajustes:** usuarios, reglas, ticket e impresora, respaldo y restauración, y bitácora.
12. **Prueba de concepto en un equipo de gama media-baja:** medir arranque (≤ 30 s), respuesta (≤ 1 s) e impresión.

Termina y prueba cada paso antes de pasar al siguiente.

---

## 14. Fuera de alcance de la versión 1 (la versión 2 agrega la báscula)

- inventario y existencias;
- facturación CFDI;
- app móvil y consulta remota;
- nube o sincronización;
- varias cajas o varias sucursales;
- lealtad o marketing;
- venta en espera;
- contabilidad completa.

**No** implementes nada de esta lista aunque parezca fácil. Si una tarea lo requiere, pregunta primero.

---

## 15. Cómo trabajar en este repositorio

- Antes de una tarea grande, propón un plan corto y señala las reglas (RN o P) que vas a tocar.
- No inventes reglas de negocio. Si falta una, pregunta y anota la respuesta en `docs/decisiones.md` con la fecha.
- Si cambias una regla o una decisión técnica, actualiza este archivo y `docs/decisiones.md` en el mismo commit.
- La aplicación nunca envía datos a internet. No agregues telemetría, actualizaciones automáticas ni servicios en línea.
- Los mensajes y pantallas no prometen ocultar información a ninguna autoridad (RF-68).
