# Pantallas del prototipo y vistas WPF

| Dato | Valor |
|---|---|
| Identificador | POS-PAN |
| Versión del documento | 1.1 (versión 2 del sistema) |
| Fecha | 2026-11-30 |
| Autor | Enrique Xavier Marin Feliciano |
| Estado | Vigente para la rama `2.0` |
| Producto de trabajo | Diseño de software: interfaz de usuario (MoProSoft / ISO/IEC 29110; índice en `README.md`) |

Antes del 2026-11-26 el proyecto no estaba en Git; desde esa fecha el historial detallado de cada cambio está en Git (`git log -- <archivo>`).

- Prototipo: https://www.figma.com/design/WGRT4WDsTOyEHqn03pDAzU (página "Prototipo"). Usa datos ficticios.
- Para abrir un nodo, agrega `?node-id=` al enlace con el id cambiando `:` por `-`. Ejemplo: `2:5` se escribe `node-id=2-5`.
- Vista: `*View` es una pantalla completa y `*Dialog` es una ventana sobre otra pantalla, con fondo oscurecido.
- Rol: con qué usuario se ve en el prototipo. Lo "solo dueño" también se valida en Aplicación (CLAUDE.md, sección 7).

## Entrada y pantallas principales

| Figma | Nodo | Vista WPF | Rol | RF principales |
|---|---|---|---|---|
| 01 Acceso | 2:3 | `AccesoView` | Todos | RF-01 |
| 01b Abrir caja (al iniciar sesión) | 34:293 | `AbrirCajaDialog` | Todos | RF-39 |
| 02 Inicio | 2:4 | `InicioView` | Todos | RF-48 a RF-53 |
| 03 Ventas | 2:5 | `VentasView` | Todos | RF-09, RF-16 a RF-27 |
| 03b Cobrar en efectivo | 55:457 | `CobroDialog` | Todos | RF-21, RF-22, RF-25 |
| 03c Venta cobrada (ticket) | 57:482 | `VentaCobradaDialog` | Todos | RF-28 |
| 03d Venta a crédito | 57:747 | `VentaCreditoDialog` | Todos | RF-21, RF-34, RF-36 |
| 03e Ventas · surtiendo pedido | 60:719 | `VentasView` (modo pedido) | Todos | RF-33 |
| 03f Error: la impresora no responde | 75:1032 | `ErrorImpresoraDialog` | Todos | RF-29 |
| 03g Error: cantidad no válida | 75:1237 | `CantidadDialog` (validación, versión 2) | Todos | RF-18, RN-12 |
| 04 Reportes · Ventas | 2:6 | `ReportesView` (pestaña Ventas) | Dueño | RF-54 a RF-61 |
| 04b Reportes · Gastos | 72:932 | `ReportesView` (Gastos) | Dueño | RF-54 |
| 04c Reportes · Cuentas por cobrar | 72:1209 | `ReportesView` (Cuentas) | Dueño | RF-54, RF-37 |
| 04d Reportes · Descuentos | 74:982 | `ReportesView` (Descuentos) | Dueño | RF-62 |
| 04e Reportes · Cortes de caja | 74:1294 | `ReportesView` (Cortes) | Dueño | RF-54, RN-17 |

## Clientes, cobros y pedidos

| Figma | Nodo | Vista WPF | Rol | RF principales |
|---|---|---|---|---|
| 05 Clientes | 2:8 | `ClientesView` | Cajero | RF-12 |
| 05b Editar cliente | 35:314 | `ClienteEditorDialog` | Cajero (crédito bloqueado) | RF-12, RN-22 |
| 05c Nuevo cliente | 35:484 | `ClienteEditorDialog` | Cajero | RF-12 |
| 05d Dar de baja cliente | 35:795 | `BajaClienteDialog` | Dueño | RF-13, RN-20 |
| 05e Estado de cuenta (imprimible) | 62:607 | `EstadoCuentaView` | Todos | RF-38 |
| 05f Clientes dados de baja | 62:835 | `ClientesBajaDialog` | Cajero (reactivar bloqueado) | RF-13 |
| 05g Agregar precio especial | 65:733 | `PrecioEspecialDialog` | Dueño | RF-14 |
| 05h Clientes (vista del dueño) | 75:1475 | `ClientesView` | Dueño | RF-12 a RF-14 |
| 06 Registrar abono | 2:9 | `AbonoView` | Todos | RF-35, RN-18 |
| 07 Nuevo pedido | 2:10 | `PedidoEditorView` | Todos | RF-30, RN-19 |
| 07b Editar pedido | 59:532 | `PedidoEditorView` (edición) | Todos | RF-31, P-01 |
| 07c Cancelar pedido | 60:557 | `CancelarPedidoDialog` | Todos | RF-31 |

## Dinero y control

| Figma | Nodo | Vista WPF | Rol | RF principales |
|---|---|---|---|---|
| 08 Gastos | 2:12 | `GastosView` | Cajero | RF-43 a RF-47 |
| 08b Retiros y otros ingresos | 36:387 | `GastosView` (pestaña Retiros) | Dueño | RF-41, RF-42 |
| 08c Nuevo gasto recurrente | 67:757 | `GastoRecurrenteDialog` | Dueño | RF-46, P-05 |
| 08d Gastos (vista del dueño) | 75:1612 | `GastosView` | Dueño | RF-43, RF-46 |
| 09 Corte de caja | 2:13 | `CorteView` | Todos | RF-40, RN-10 |
| 10 Autorización del dueño | 2:14 | `AutorizacionDialog` | Todos (pide el PIN del dueño) | RF-19, RF-24, RF-20, RF-36 |

## Administración (solo el dueño)

| Figma | Nodo | Vista WPF | RF principales |
|---|---|---|---|
| 11 Catálogo | 2:16 | `CatalogoView` | RF-05, RF-07, RF-11 |
| 11b Categorías del catálogo | 39:407 | `CategoriasDialog` | RF-06, RN-21 |
| 11c Nuevo producto | 39:759 | `ProductoEditorDialog` | RF-05 |
| 11d Editar tipo de cliente | 64:657 | `TipoClienteDialog` | RF-11, P-04 |
| 11e Ajustar precios por porcentaje | 64:995 | `AjustePreciosDialog` | RF-10, P-03 |
| 11f Editar producto | 64:1359 | `ProductoEditorDialog` (edición) | RF-05, RF-07 |
| 12 Ajustes | 2:17 | `AjustesView` | RF-66, RF-67, RF-68 |
| 12b Nuevo usuario | 69:782 | `UsuarioDialog` | RF-03 |
| 12c Restablecer PIN | 69:934 | `RestablecerPinDialog` | RF-03, P-06 |
| 12d Desactivar usuario | 69:1087 | `DesactivarUsuarioDialog` | RF-03, P-07 |
| 12e Respaldo en memoria USB | 69:1209 | `RespaldoResultadoDialog` | RF-65 |
| 12f Restaurar desde un respaldo | 69:1346 | `RestaurarDialog` | RF-65, P-08 |
| 12g Bitácora | 70:907 | `BitacoraView` | RF-04 |

En total son 46 pantallas y ventanas.

## Datos de ejemplo que deben cuadrar

Úsalos como casos de prueba.

- **Venta T-0123, cliente Taquería**:

  | Producto | Cantidad | Precio | Importe |
  |---|---|---|---|
  | Bistec | 1.250 kg | $175.00 | $218.75 |
  | Molida | 0.500 kg | $120.00 | $60.00 |
  | Chamorro | 2.000 kg | $160.00 | $320.00 |
  | Espinazo | 1.500 kg | $95.00 | $142.50 |
  | Pata | 0.800 kg | $70.00 | $56.00 |
  | Salchicha pavo 500 g | 2 pza | $43.00 | $86.00 |

  Total $883.25. Pagan $1,000.00 y el cambio es $116.75.
- **Pedido P-0121, Taquería Don Beto:** Bistec 5 kg, Molida 3 kg y Chamorro 4 kg, total $1,875.00.
- **Cuenta de Taquería Don Beto:** T-0101 tiene saldo de $420.00 y venció el 1 nov. T-0110 tiene $1,850.00 y vence el 7 nov. El saldo total es $2,270.00, con límite de $5,000.00 y plazo de 7 días. El abono de $1,000.00 del 30 oct se aplicó primero a T-0101.
- **Fondita** usa 5 % menos que el precio normal: Bistec $185.00 queda en $175.75.
- **Corte de caja de Ana:** fondo $500.00 + ventas en efectivo $6,240.00 + abonos $1,000.00 − gastos $1,130.00 − retiros $1,000.00 = esperado $5,610.00. Contó $5,560.00, así que faltan $50.00.

## Ventanas nuevas de la versión 2 (sin pantalla en Figma)

| Figma | Nodo | Vista WPF | Rol | RF principales |
|---|---|---|---|---|
| — Buscar producto (F3) | sin nodo (D-110) | `BuscarProductoDialog` | Todos | RF-09, RF-17 |
| — Cantidad e importe estimado | sin nodo (D-110, D-111) | `CantidadDialog` | Todos | RF-16, RF-18, RN-02, RN-12 |
| — Ajustes · Báscula | sin nodo (D-111) | `AjustesView` (tarjeta Báscula) | Dueño | RNF-21 |
