# POS Carnicería Princesa

<p align="center">
  <img src="src/PosPrincesa.App/Recursos/Iconos/logo-pos.svg" alt="Logo" width="120">
</p>

Punto de venta de escritorio para una carnicería pequeña. Funciona **sin internet**, en una sola computadora con
Windows, y está pensado para usarse rápido con el teclado detrás del mostrador.

<!-- IMAGEN: captura principal (recomendado: la pantalla de Ventas con una venta en captura). -->
![Pantalla de ventas](docs/imagenes/ventas.png)

<!-- Si quieres insignias, descomenta y ajusta:
[.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![WPF](https://img.shields.io/badge/WPF-MVVM-0C54C2)
![SQLite](https://img.shields.io/badge/SQLite-local-003B57)
![Windows](https://img.shields.io/badge/Windows-10%2B-0078D6)
-->

## Contenido

- [¿Qué hace?](#qué-hace)
- [Capturas](#capturas)
- [Tecnologías](#tecnologías)
- [Requisitos](#requisitos)
- [Compilar y ejecutar](#compilar-y-ejecutar)
- [Estructura del proyecto](#estructura-del-proyecto)
- [Pruebas](#pruebas)
- [Documentación](#documentación)
- [Estado del proyecto](#estado-del-proyecto)
- [Licencia](#licencia)
- [Autor](#autor)

## ¿Qué hace?

| Módulo | Qué cubre |
|---|---|
| **Ventas** | Venta por kilo o por pieza, con el precio según el tipo de cliente (mostrador, taquería, fondita, cocina de eventos) o su precio especial. Descuentos, cobro en efectivo o a crédito y ticket impreso. |
| **Clientes y crédito** | Clientes de negocio con límite de crédito y plazo, abonos repartidos entre sus tickets, saldo a favor y estado de cuenta. |
| **Pedidos** | Pedidos con fecha de entrega y precio fijado al capturarlos; se surten desde Ventas. |
| **Caja** | Apertura con fondo inicial y corte por turno con el efectivo esperado contra el contado. |
| **Gastos** | Gastos por categoría, gastos recurrentes con aviso, retiros del dueño y otros ingresos. |
| **Reportes** | Ventas, gastos, cuentas por cobrar, descuentos y cortes, con exportación a Excel y PDF. |
| **Catálogo** | Productos, categorías, tipos de cliente, listas de precios e historial de cambios de precio. |
| **Ajustes** | Usuarios con PIN, reglas del negocio, ticket e impresora, báscula, respaldos y bitácora. |

**Versión 2** (rama `2.0`):

- Báscula por puerto serie: el peso llega solo a la venta.
- Código de barras para cualquier producto con un lector USB.
- Nueva captura de venta: código, búsqueda por categoría y ventana de cantidad con el importe estimado.

**Pensado para el mostrador:**

- Se puede registrar una venta completa sin ratón: F1 Nueva venta, F3 Buscar producto, F12 Cobrar, etc.
- Dos roles: **Dueño** y **Cajero**. Las acciones sensibles (descuentos altos, cancelaciones, precio manual) piden el
  PIN del dueño y quedan en la bitácora.
- Respaldo automático diario y después de cada corte; respaldo manual en memoria USB.
- Los datos nunca salen de la computadora: sin nube, sin telemetría y sin actualizaciones automáticas.

**Fuera de alcance:** inventario, facturación CFDI, varias cajas o sucursales, y app móvil.

## Capturas

<!-- Pon las imágenes en docs/imagenes/ con estos nombres o cambia las rutas.
     Usa datos ficticios en las capturas. -->

### Acceso y apertura de caja
![Acceso con PIN](docs/imagenes/acceso.png)
<!-- Opcional: docs/imagenes/abrir-caja.png -->

### Inicio
<!-- Pedidos del día y cuentas por cobrar, con el buscador. -->
![Inicio](docs/imagenes/inicio.png)

### Ventas
![Captura de venta](docs/imagenes/ventas.png)
![Buscar producto](docs/imagenes/buscar-producto.png)
![Ventana de cantidad con báscula](docs/imagenes/cantidad.png)
![Cobro en efectivo](docs/imagenes/cobro.png)

### Clientes y abonos
![Clientes](docs/imagenes/clientes.png)
![Registrar abono](docs/imagenes/abono.png)

### Pedidos
![Nuevo pedido](docs/imagenes/pedido.png)

### Corte de caja
![Corte de caja](docs/imagenes/corte.png)

### Reportes
![Reportes](docs/imagenes/reportes.png)

### Catálogo y ajustes
![Catálogo](docs/imagenes/catalogo.png)
![Ajustes](docs/imagenes/ajustes.png)

<!-- Opcional: un GIF corto de una venta hecha solo con el teclado.
![Venta con teclado](docs/imagenes/venta-teclado.gif)
-->

## Tecnologías

| Pieza | Elección |
|---|---|
| Lenguaje | C# sobre .NET 10 (LTS) |
| Interfaz | WPF con patrón MVVM (CommunityToolkit.Mvvm) |
| Datos | EF Core + SQLite, en un archivo local con modo WAL |
| Inyección de dependencias | Microsoft.Extensions.Hosting |
| Exportación | ClosedXML (Excel) y QuestPDF (PDF) |
| Ticket | Impresora térmica USB con comandos ESC/POS propios |
| Báscula | Puerto serie con `System.IO.Ports` |
| Pruebas | xUnit |
| Fuente | Atkinson Hyperlegible (SIL OFL 1.1) |

Arquitectura en capas: **Dominio** (reglas de negocio, sin dependencias) → **Aplicación** (casos de uso y permisos)
→ **Infraestructura** (base de datos, impresión, respaldo) → **App** (WPF).

<!-- IMAGEN opcional: diagrama de arquitectura o de clases.
![Arquitectura](docs/imagenes/arquitectura.png)
-->

## Requisitos

- Windows 10 o superior.
- [SDK de .NET 10](https://dotnet.microsoft.com/download) para compilar.
- Opcional: impresora térmica USB (ESC/POS), lector de código de barras USB y báscula con puerto serie.

## Compilar y ejecutar

```bash
dotnet restore
dotnet build PosPrincesa.sln
dotnet run --project src/PosPrincesa.App
```

La primera vez, la App pide el nombre del dueño y su PIN, y ofrece cargar una plantilla de catálogo.
Los datos se guardan en `%LOCALAPPDATA%\PosPrincesa\datos.db`.

Para probar con datos de ejemplo, consulta la guía de operación en `docs/guia-de-operacion.docx`.

<!-- Si publicas un instalador o un .zip en Releases, agrega aquí el enlace de descarga. -->

## Estructura del proyecto

```
src/
  PosPrincesa.Dominio/          reglas de negocio, entidades y tipos de valor
  PosPrincesa.Aplicacion/       servicios (casos de uso), permisos y puertos
  PosPrincesa.Infraestructura/  EF Core, SQLite, impresión, respaldo, exportación y báscula
  PosPrincesa.App/              interfaz WPF (vistas y ViewModels)
tests/                          pruebas de Dominio, Aplicación e Infraestructura
herramientas/                   generador de datos y medición de rendimiento
docs/                           requisitos, diseño, pruebas y decisiones
```

## Pruebas

```bash
dotnet test
```

Cada regla de negocio (RN-xx) tiene pruebas unitarias con su identificador en el nombre, por ejemplo
`RN01_PrecioEspecial_GanaSobreListaDelTipo`. Los servicios se prueban contra SQLite en memoria.

<!-- IMAGEN opcional: resultado de dotnet test. -->

## Documentación

La carpeta [`docs/`](docs/README.md) sigue la estructura de MoProSoft (NMX-I-059/02-NYCE) e ISO/IEC 29110:

| Documento | Contenido |
|---|---|
| `SRS_POS_Carniceria_Princesa_v1.4.docx` | Especificación de requisitos |
| `diseno-de-software.docx` | Arquitectura, componentes, datos y flujos |
| `guia-de-operacion.docx` | Instalación, configuración, respaldos y problemas comunes |
| `plan-de-pruebas.md` | Estrategia, trazabilidad y reporte de pruebas |
| `decisiones.md` | Bitácora de decisiones técnicas |
| `pantallas.md` | Las pantallas del prototipo y su vista en la App |

<!-- Si el prototipo de Figma es público, agrega su enlace aquí. -->

## Estado del proyecto

- **Versión 1** (rama `master`): completa.
- **Versión 2** (rama `2.0`): báscula, código de barras y nueva captura de venta.
- Los requisitos aún no se validan con el negocio real; algunas reglas pueden cambiar.

<!-- Ajusta este apartado cuando la App se instale en la carnicería. -->

## Licencia

<!-- PENDIENTE: elige una licencia (por ejemplo MIT o "todos los derechos reservados") y agrega el archivo LICENSE.
     Sin licencia, nadie más puede reutilizar el código legalmente. -->

Por definir.

## Autor

Enrique Xavier Marin Feliciano
<!-- Agrega tu perfil de GitHub o LinkedIn si quieres. -->
