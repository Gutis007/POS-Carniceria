# Plan de pruebas — POS Carnicería Princesa

| Dato | Valor |
|---|---|
| Identificador | POS-PDP |
| Versión del documento | 1.5 (versión 2 del sistema) |
| Fecha | 2026-11-30 |
| Autor | Enrique Xavier Marin Feliciano |
| Producto | POS Carnicería Princesa (WPF, .NET 10, SQLite) |
| Requisitos de referencia | SRS v1.4 (`docs/requisitos.md`), CLAUDE.md y `docs/decisiones.md` |
| Estado | Vigente para la rama `2.0` |

**Historial**

| Versión | Fecha | Cambio |
|---|---|---|
| 1.0 | 2026-11-25 | Primera versión: estrategia, casos, trazabilidad y reporte |
| 1.1 | 2026-11-25 | Brechas cerradas (RF-15, RF-47, RF-68, RNF-27 y RNF-09) |
| 1.2 | 2026-11-26 | Versión 2 del sistema (D-109 a D-112), revisión manual M-13 a M-17 y medición de volumen |
| 1.3 | 2026-11-30 | Versión probada con su commit; correspondencia completa con MoProSoft e ISO/IEC 29110 |
| 1.4 | 2026-11-30 | Trazabilidad contra el SRS v1.4: RF-69 a RF-71 nuevos y RF-09, RF-18 y RNF-21 con su texto nuevo |
| 1.5 | 2026-11-30 | Acomodo del ticket (D-115): P-11, pruebas D115 y revisión manual M-18 |

Este documento reúne en un solo lugar cómo se prueba el sistema, qué está probado y qué falta. Sigue lo que piden a
una entidad muy pequeña la norma mexicana **NMX-I-059/02-NYCE (MoProSoft)** y su sucesora internacional
**ISO/IEC 29110** (perfil básico): un plan de pruebas, casos de prueba, un registro de trazabilidad hacia los
requisitos y un reporte de pruebas. Las pruebas existían antes que este plan; aquí se documentan y se ordenan.

> Los nombres de los productos de trabajo de MoProSoft e ISO/IEC 29110 de la sección 11 se tomaron de las
> descripciones públicas de las normas. Antes de una evaluación formal, confírmalos con el texto oficial (NYCE).

## 1. Alcance

**Se prueba:** las reglas de negocio (RN-01 a RN-22), las reglas provisionales (P-01 a P-10), los requisitos
funcionales (RF) y no funcionales (RNF) del SRS v1.4 y las decisiones técnicas que cambian el comportamiento
(D-xx de `docs/decisiones.md`).

**No se prueba**, porque está fuera de alcance (CLAUDE.md, sección 14; la báscula entró en la versión 2): inventario, CFDI,
app móvil, nube, varias cajas, lealtad, venta en espera y contabilidad completa.

## 2. Estrategia: niveles de prueba

| Nivel | Qué cubre | Cómo | Proyecto |
|---|---|---|---|
| Unitarias del dominio | Reglas de negocio, tipos de valor (Dinero, Cantidad, Folio, Porcentaje), entidades | xUnit, sin base de datos; reloj falso (`IReloj`) | `tests/PosPrincesa.Dominio.Tests` (177) |
| Integración de servicios | Casos de uso de Aplicación con permisos, bitácora, folios y transacciones | xUnit con SQLite en memoria; sin mocks del DbContext (CLAUDE.md §11) | `tests/PosPrincesa.Aplicacion.Tests` (127) |
| Integración de infraestructura | Persistencia, migraciones, semilla, respaldo, ticket ESC/POS y contraste de colores (RNF-09) | xUnit con SQLite en memoria o archivos temporales; los colores se leen de `Tokens.xaml` | `tests/PosPrincesa.Infraestructura.Tests` (67) |
| Arquitectura | Que cada capa no dependa de lo prohibido (RNF-20) | Pruebas de referencias entre ensamblados | `ReglasDeCapasTests` en los tres proyectos |
| Sistema (manual) | Pantallas, teclado, textos y estados | Lista de revisión de la sección 7, en la App con datos de prueba | — |
| Rendimiento | Arranque, respuesta y volumen | `herramientas/medir.ps1` con datos de `PosPrincesa.Medicion` | `docs/prueba-de-concepto.md` |
| Aceptación | Que el negocio real lo pueda usar | Prueba con el dueño y los cajeros | **Pendiente** (puerta G1) |

## 3. Técnicas de diseño de casos

- **Valores límite:** cantidades 0, 100.000 y 100.001 kg; descuento en 10 % y 10.01 %; PIN de 4 dígitos; escala
  de 80 a 100 %; código de barras de 4 a 48 caracteres.
- **Clases de equivalencia:** kilo y pieza; Dueño y Cajero; cliente activo, de baja o sin cliente; efectivo,
  tarjeta, transferencia y crédito.
- **Tablas de decisión:** prioridad del precio (RN-01) y permisos por rol (CLAUDE.md §7, `PoliticaPermisos`).
- **Transición de estados:** venta (EnCaptura → Cobrada → Cancelada), pedido (Pendiente → Surtido / Cancelado) y
  turno (abierto → cerrado).
- **Datos del prototipo como oráculo:** la venta T-0123 da $883.25 y $116.75 de cambio; el pedido P-0121, la
  cuenta de Taquería Don Beto y los cortes del prototipo. Lo que muestran las pantallas y lo que calcula el
  sistema deben coincidir.

## 4. Identificación de los casos

Cada prueba automática lleva en su nombre el identificador de lo que verifica y una frase con el resultado
esperado, por ejemplo `RN04_DescuentoJustoEnElLimite_NoRequiereAutorizacion`. Prefijos usados: `RF`, `RNF`, `RN`,
`P` (provisional), `D` (decisión), `Q` (pregunta pendiente) y `Prototipo`. Con eso, la matriz de la sección 9 se
genera a partir de los nombres. Las pruebas de una regla provisional (P-xx) o de un valor por confirmar (Q-xx) se
cambian junto con la regla cuando el usuario la confirme.

## 5. Entorno

| Elemento | Valor |
|---|---|
| Sistema operativo | Windows 11 Home (64 bits); Windows 10 sin probar |
| SDK | .NET SDK 11.0.100, compilando para `net10.0` y `net10.0-windows` |
| Base de datos de prueba | SQLite en memoria (automáticas) y carpetas creadas con `PosPrincesa.Medicion` (manuales) |
| Usuarios de prueba | Don Chuy (Dueño, PIN 1234), Ana (Cajera, 1111), Luis (Cajero, 2222), solo en datos generados |
| Hardware real | Impresora térmica (Q-34), lector de código de barras (Q-40) y báscula por puerto serie (Q-41) **no disponibles** todavía |

Los datos de prueba nunca se cargan en la carpeta real del negocio: `PosPrincesa.Medicion` se niega a escribir
donde ya hay `datos.db`, y la App los abre con `--carpetaDatos`.

## 6. Criterios

**Para empezar a probar:** la solución compila (`dotnet build PosPrincesa.sln`) sin advertencias, porque
`TreatWarningsAsErrors` está activo en todos los proyectos.

**Para dar por terminada una tarea** (CLAUDE.md §3 y §11):
- `dotnet test` en verde, sin pruebas omitidas;
- toda regla RN o P nueva o cambiada tiene su prueba con el identificador en el nombre;
- si la tarea toca pantallas, se revisan en la App los puntos de la sección 7 que apliquen.

**Para detener las pruebas:** una falla en una regla de dinero (RN-02, RN-03, RN-10, RN-11, RN-18) o en la
persistencia de ventas cobradas (RF-25, RNF-16) bloquea la entrega hasta corregirla.

**Para liberar a producción** (todavía no se cumple): lo anterior, más la prueba de aceptación con el negocio
real, la prueba con la impresora y el lector reales, y la medición en el equipo de la carnicería (RNF-01, RNF-03,
RNF-19).

## 7. Revisión manual de pantallas (sistema)

Se hace con la App abierta con datos de prueba (`--carpetaDatos`). Cada punto se marca como cumplido o no, con
fecha, en el reporte de la sección 10.

| # | Qué revisar | Requisito |
|---|---|---|
| M-01 | Una venta de 3 renglones se registra y se cobra solo con teclado | RNF-11, RF-26 |
| M-02 | Los atajos F1, F2, F3, F5, F9, F12, Supr, + y − funcionan y se ven en pantalla | RF-26, D-101 |
| M-03 | El menú superior tiene el orden Inicio, Ventas, Clientes, Gastos, Corte, Reportes, Catálogo, Ajustes | RF-64 |
| M-04 | Inicio muestra solo las dos listas y el buscador; Surtir, Abonar y Nuevo pedido funcionan | RF-48 a RF-53 |
| M-05 | Cada estado (Atrasado, Hoy, Próximo, Vencida, Por vencer, Al corriente) lleva texto o icono | RNF-10 |
| M-06 | Los mensajes de error dicen qué pasó y qué hacer, sin términos contables | RNF-07 |
| M-07 | Tamaños de texto y botones a 100 % de escala; a 70 % sigue siendo legible; Ajustes solo ofrece los tamaños que caben y en ninguno se corta el menú | RNF-08, D-96, D-108 |
| M-08 | Pantalla completa, F11 a ventana, Salir y Cerrar punto de venta | D-96, D-97, D-98 |
| M-09 | Las tablas (Catálogo, Reportes) se reacomodan al cambiar el tamaño de la ventana | — |
| M-10 | Sustituido por M-14 en la versión 2: las pestañas de categoría ahora están en la ventana "Buscar producto" (D-110) | RF-09 |
| M-11 | Con un cliente en la venta aparece "Repetir última compra" y carga sus renglones con los precios de hoy | RF-15, D-102 |
| M-12 | "¿Qué datos guarda?" se abre desde el inicio de sesión y desde Ajustes y muestra las carpetas reales | RF-68, RNF-27, D-103 |
| M-13 | Ventas: escanear (o escribir el código y Enter) un producto por pieza agrega 1; uno por kilo abre la ventana de cantidad | D-109, D-110 |
| M-14 | F3 abre la búsqueda con pestañas (★ Favoritos primero) y columnas nombre, categoría y precio del cliente; flechas, Enter y Esc funcionan | D-110, RNF-11 |
| M-15 | La ventana de cantidad muestra el importe estimado; por kilo toma el peso de la báscula y F2 pesa otra vez; sin báscula avisa que se escriben los kilos | D-110, D-111 |
| M-16 | Pedidos: el mismo flujo de código, búsqueda y cantidad, con los precios del cliente del pedido | D-110 |
| M-17 | Ajustes → Báscula: puertos, velocidad, comando, Probar y Guardar (solo el dueño) | D-111 |
| M-18 | Ajustes → Acomodo del ticket: ▲ ▼ cambian el orden, las casillas cambian la vista previa al momento, Guardar lo conserva al volver a abrir y "Regresar al ticket original" lo restablece | D-115 |

## 8. Cómo se ejecutan

```powershell
dotnet build PosPrincesa.sln
```

```powershell
dotnet test
```

```powershell
dotnet test tests/PosPrincesa.Dominio.Tests
```

Datos para la revisión manual (30 días con 20 ventas por día) y la App con esos datos:

```powershell
dotnet run --project herramientas/PosPrincesa.Medicion -c Release -- C:\Prueba\Datos 30 20
```

```powershell
dotnet run --project src/PosPrincesa.App -- --carpetaDatos C:\Prueba\Datos
```

La medición de rendimiento se describe en `docs/prueba-de-concepto.md`.

## 9. Matriz de trazabilidad (requisito → prueba)

Cobertura:
- **Directa:** al menos una prueba lleva el identificador del requisito.
- **Indirecta:** lo verifican pruebas de otra regla o decisión (por ejemplo RF-22, folios, lo verifican las de RN-07).
- **Manual o medición:** se verifica en la App (sección 7), por inspección de código o con `medir.ps1`.
- **Sin verificar:** no hay prueba ni revisión registrada. Ver la sección 12.

### 9.1 Resumen

| Grupo | Total | Directa | Indirecta | Manual o medición | Sin verificar |
|---|---|---|---|---|---|
| Funcionales (RF) | 71 | 38 | 26 | 7 | 0 |
| No funcionales (RNF) | 27 | 4 | 10 | 10 | 3 |
| Reglas de negocio (RN) | 22 | 22 | 0 | 0 | 0 |
| Provisionales (P) | 11 | 11 | 0 | 0 | 0 |
| **Total** | **131** | **75** | **36** | **17** | **3** |

### 9.2 Decisiones con prueba propia

Además de los requisitos, 39 decisiones y preguntas resueltas tienen pruebas con su identificador en el nombre:
D-11, D-18, D-20, D-21, D-30, D-33, D-37, D-38, D-40, D-43, D-44, D-45, D-50, D-51, D-53, D-55, D-57, D-61, D-62, D-70, D-72, D-75, D-77, D-84, D-86, D-87, D-90, D-92, D-96, D-99, D-100, D-101, D-108, D-109, D-110, D-111, D-115, Q-09 y Q-39.

Otras 66 pruebas no llevan identificador en el nombre: verifican piezas de apoyo, por ejemplo `Dinero`,
`Cantidad`, el lector de montos, la persistencia o las pantallas del prototipo (`Pantalla04c_…`). Las que respaldan
un requisito aparecen en la matriz como cobertura indirecta.

### 9.3 Matriz completa

| ID | Requisito | Prioridad | Cobertura | Pruebas o verificación |
|---|---|---|---|---|
| RF-01 | Solicitar usuario y PIN o contraseña antes de permitir el acceso a cualquier pantalla. | Debe | Directa | `RF01_ListaDeAcceso_CajerosPrimeroYDuenoAlFinal`, `RF01_PinIncorrecto_NoIniciaSesion`, `RF01_PrimerIngreso_DuenoCreaSuPinYEntra` |
| RF-02 | Distinguir dos roles, Dueño y Cajero, y limitar las funciones según el rol conforme a la tab… | Debe | Indirecta | `Permisos_CadaPermisoTieneRegla`, `Seccion7_ElCajeroNoEntraAAjustes`, `Seccion7_ElCajeroSoloConsultaElCatalogo`, `Seccion7_SoloElDuenoVeLosReportes` |
| RF-03 | Permitir al Dueño crear usuarios, desactivarlos y restablecer su PIN o contraseña. | Debe | Directa | `RF03_CrearUsuario_NombreUnico_YQuedaEnLaBitacora` |
| RF-04 | Registrar en una bitácora de solo agregar el usuario, la acción, la fecha y la hora de cada… | Debe | Directa | `RF04_Bitacora_FiltrosPorDiaUsuarioYCategoria` |
| RF-05 | Permitir al Dueño crear, editar y activar o desactivar productos con nombre, categoría, unid… | Debe | Directa | `RF05_AltaDeProducto_QuedaEnElHistorialYEnLaBitacora` |
| RF-06 | Permitir al Dueño crear, renombrar y ordenar las categorías de producto (por ejemplo Res, Ce… | Debe | Directa | `RF06_CategoriasSeOrdenanComoLasPoneElDueno` |
| RF-07 | Conservar el historial de cambios de precio de cada producto con fecha, usuario, precio ante… | Debe | Directa | `RF07_CambioDePrecio_QuedaEnElHistorial_DelMasRecienteAlMasAntiguo` |
| RF-08 | Ofrecer, en la configuración inicial, una plantilla editable de categorías y productos habit… | Debería | Indirecta | `D21_PlantillaCatalogo_TraeProductosSinPrecioYDesactivados`, `D21_PlantillaSoloSeOfreceAlDuenoConCatalogoVacio`, `D45_PlantillaCatalogo_QuedaAnotadaEnLaConfiguracion` |
| RF-09 | Mostrar, en la ventana "Buscar producto" (F3) de Ventas y Pedidos, pestañas por categoría c… | Debería | Indirecta | `RN01_CatalogoParaVenta_MuestraElPrecioDelClienteDeLaVenta`, Pestañas y botones: revisión manual en la App |
| RF-10 | Permitir ajustar los precios de varios productos por porcentaje y generar una lista de preci… | Podría | Indirecta | `P03_AjustePorPorcentaje_SoloCambiaPrecioNormal_YDejaHistorial`, Lista de precios impresa (D-76): sin prueba con impresora real (Q-34) |
| RF-11 | Permitir al Dueño configurar tipos de cliente (por ejemplo precio normal, taquería, fondita)… | Debe | Indirecta | `RN01_PreciosPorTipo_ListaPropiaYPorcentaje`, `P04_CambiarTipoDeCliente_NoAlteraVentasEnCaptura` |
| RF-12 | Permitir al Dueño y al Cajero registrar y editar clientes con nombre, tipo de cliente y telé… | Debe | Directa | `RF12_RN22_CajeroDaDeAltaYEdita_PeroNoCambiaElCredito` |
| RF-13 | Permitir solo al Dueño dar de baja un cliente cuyo saldo sea $0.00 y que no tenga pedidos pe… | Debe | Indirecta | `RN20_Baja_SoloSinSaldo_SoloElDueno_YSeReactiva`, `RN20_ClienteSinSaldoNiPedidos_SeDaDeBajaYConservaSusDatos` |
| RF-14 | Permitir solo al Dueño fijar un precio especial por cliente y por producto, que prevalezca s… | Debería | Directa | `RF14_CompararConLaLista_ComoElPrototipo`, `RF14_PrecioEspecial_SoloElDueno_GanaSobreLaLista_YSeQuita` |
| RF-15 | Permitir cargar en una venta nueva los renglones de la última compra de un cliente. | Debería | Directa | `RF15_RepetirUltimaCompra_MismasCantidades_PreciosDeHoy_YOmiteLoQueYaNoSeVende` |
| RF-16 | Registrar cada venta de mostrador en el momento de la venta, con uno o más renglones de prod… | Debe | Indirecta | `Prototipo_T0123_Taqueria_SeCobraConFolioYCambio`, `VentaT0123_SeGuardaYSeLeeIgual` |
| RF-17 | Permitir seleccionar el cliente o el tipo de cliente al iniciar la venta y proponer el preci… | Debe | Directa | `RF17_OpcionesDeCliente_TiposYClientesActivos` |
| RF-18 | Capturar la cantidad en una ventana que muestre el importe estimado: en kilos, con hasta tr… | Debe | Indirecta | RN12_* (8 pruebas de cantidad) |
| RF-19 | Permitir aplicar un descuento a la venta, por porcentaje o por monto, con motivo, y exigir l… | Debe | Indirecta | RN04_* (8 pruebas de descuento) |
| RF-20 | Permitir cambiar manualmente el precio de un renglón solo a un usuario con permiso, dejando… | Debería | Directa | `RF20_PrecioManual_SiemprePidePinDelDueno` |
| RF-21 | Registrar la forma de pago de la venta (efectivo, tarjeta, transferencia o crédito) y exigir… | Debe | Indirecta | `RN05_CreditoSinCliente_NoSeCobra`, `Cobro_EnEfectivoMenorQueElTotal_Falla`, `Cambio_LoCalculaElDominio`, `D50_BilletesDelCobro_SonFijos` |
| RF-22 | Asignar a cada venta cobrada un folio consecutivo único con el formato T-0000. | Debe | Indirecta | RN07_* (6 pruebas de folios) |
| RF-23 | Permitir quitar o corregir un renglón antes de cobrar, sin autorización. | Debe | Directa | `RF23_CorregirCantidad_SinAutorizacion`, `RF23_QuitarRenglon_AntesDeCobrar` |
| RF-24 | Exigir motivo y autorización del Dueño para cancelar una venta ya cobrada, conservar la vent… | Debe | Indirecta | `RN06_CancelarVentaCobrada_PidePinDelDueno`, `RN06_VentaCobrada_SoloPasaACanceladaConMotivoYAutorizacion`, `D55_TicketsDelTurno_YVerificarCancelacion` |
| RF-25 | Guardar cada venta cobrada de forma inmediata en el almacenamiento local. | Debe | Indirecta | `VentaT0123_SeGuardaYSeLeeIgual`, `D18_LaBaseQuedaEnModoWal` |
| RF-26 | Ofrecer atajos de teclado visibles en pantalla para las acciones frecuentes de venta (F1 Nue… | Debería | Manual o medición | Revisión manual en la App (F1 a F12, Supr, + y −) |
| RF-27 | Mostrar en la pantalla de Ventas una barra de estado con el folio de la venta, la hora de ap… | Debería | Indirecta | `D53_BarraDeEstado_FolioSiguienteYCajaAbierta` |
| RF-28 | Imprimir un ticket con folio al cobrar una venta, cuando el negocio tenga impresora. | Debería | Indirecta | `D84_Ticket_RespetaElAnchoDelPapel_ConAcentosEnPc850`, `D90_CajonDeDinero_SoloCuandoElTicketLoPide`, `D115_Acomodo_CambiaOrdenDatosYTamano_DelTicket`, `D115_NombreGrande_SeParteALaMitadDeColumnas`, Sin prueba con impresora real (Q-34) |
| RF-29 | Informar con un mensaje claro cuando la impresión falle y permitir reintentar sin perder la… | Debería | Indirecta | `P09_SiLaImpresoraFalla_LaVentaQuedaGuardada_YSeReimprime`, `P09_F9_ReimprimeLaUltimaVentaDeQuienTieneLaSesion` |
| RF-30 | Permitir crear un pedido de un cliente con renglones de producto y cantidad, fecha y hora de… | Debe | Indirecta | `Prototipo_P0121_SeGuardaConFolioYPreciosDeSuLista`, `SinRenglones_NiClienteActivo_NoSeGuarda`, `PedidoP0121_SeGuardaConFolioYPrecioFijado` |
| RF-31 | Permitir editar y cancelar un pedido pendiente. | Debe | Directa | `RF31_Cancelar_PideMotivo_YElFolioNoSeReutiliza` |
| RF-32 | Clasificar cada pedido pendiente como Atrasado, Hoy o Próximo según la regla RN-08. | Debe | Indirecta | RN08_* (5 pruebas de clasificación de pedidos) |
| RF-33 | Permitir surtir un pedido cargando sus renglones, con los precios fijados al capturarlo, en… | Debería | Directa | `RF33_P02_Surtir_ConPreciosDelPedido_AjustandoCantidad_YQuedaSurtido`, `RF33_SiHayVentaEnCaptura_NoSeSurte` |
| RF-34 | Generar un saldo por cobrar ligado al cliente cuando una venta se cobre a crédito. | Debe | Directa | `RF34_CreditoConCliente_CreaCuentaPorCobrarConVencimiento` |
| RF-35 | Registrar abonos de un cliente con monto, forma de pago, fecha y usuario, y reducir su saldo… | Debe | Directa | `RF35_Abono_ReduceElSaldo_QuedaEnBitacora_YCuentaEnElCorte` |
| RF-36 | Advertir y exigir la autorización del Dueño cuando una venta a crédito haga que el saldo del… | Debería | Directa | `RF36_CreditoSobreElLimite_PidePinDelDueno`, `RF36_EvaluarCredito_SaldoLimiteYVencimiento` |
| RF-37 | Clasificar cada cuenta por cobrar como Al corriente, Por vencer o Vencida según la regla RN-09. | Debe | Indirecta | RN09_* (2 pruebas), `Prototipo_CuentaDonBeto_SaldoYEstados` |
| RF-38 | Generar un estado de cuenta imprimible por cliente con saldo, movimientos e historial de abo… | Debe | Directa | `RF38_EstadoDeCuenta_ComoElPrototipo` |
| RF-39 | Mostrar, inmediatamente después de iniciar sesión y cuando el usuario no tenga un turno abie… | Debe | Directa | `RF39_AbrirCaja_UnTurnoAbiertoPorUsuario` |
| RF-40 | Realizar el corte de caja del turno en la pantalla Corte, comparando el efectivo esperado (R… | Debe | Directa | `RF40_CorteDeAna_CalculaEsperadoYCierraLaSesion` |
| RF-41 | Permitir solo al Dueño registrar, en la pestaña Retiros y otros ingresos de la pantalla Gast… | Debería | Directa | `RF41_RN14_RetiroYOtroIngreso_SoloElDueno_EnElTurnoDeLaCaja_NoSonGastos` |
| RF-42 | Permitir solo al Dueño registrar, en la misma pestaña, otros ingresos de efectivo distintos… | Podría | Indirecta | `RF41_RN14_RetiroYOtroIngreso_SoloElDueno_EnElTurnoDeLaCaja_NoSonGastos` |
| RF-43 | Permitir al Dueño y al Cajero registrar cada gasto con categoría, monto, forma de pago, fech… | Debe | Indirecta | `Prototipo_GastosDeHoy_TotalYEfectivoDeLaCaja`, `D72_SinTurnoAbiertoEnLaCaja_NoSeRegistraGasto` |
| RF-44 | Ofrecer categorías de gasto editables, inicialmente: compra de carne, sueldos, renta o cuota… | Debe | Directa | `RF44_D75_CategoriasDeGasto_SoloElDueno_SeAgreganRenombranYDesactivan` |
| RF-45 | Registrar las compras a proveedores como gasto indicando el nombre del proveedor. | Debe | Directa | `RF47_RF45_ComprobanteYProveedor_SeGuardanConElGasto_YVanALaBitacora` |
| RF-46 | Permitir definir gastos recurrentes (renta, servicios, sueldos) y mostrar un recordatorio de… | Debería | Directa | `RF46_P05_Recurrentes_SoloElDueno_SeAvisanYSePaganConElMontoReal`, `RF46_Recordatorio_CuandoFaltanLosDiasDeAvisoOMenos` |
| RF-47 | Permitir anotar el número de comprobante de un gasto. | Podría | Directa | `RF47_RF45_ComprobanteYProveedor_SeGuardanConElGasto_YVanALaBitacora` |
| RF-48 | Mostrar como primera pantalla, Inicio, la lista de pedidos pendientes con cliente, folio, de… | Debe | Manual o medición | Revisión manual en la App |
| RF-49 | Mostrar en Inicio la lista de cuentas por cobrar con cliente, folio de ticket, vencimiento,… | Debe | Manual o medición | Revisión manual en la App |
| RF-50 | Ofrecer en Inicio un buscador único que filtre a la vez ambas listas por cliente o por folio… | Debe | Indirecta | RN16_* (3 pruebas del buscador) |
| RF-51 | Ofrecer en Inicio las acciones Surtir, para pedidos, y Abonar, para cuentas por cobrar, sobr… | Debería | Manual o medición | Revisión manual en la App |
| RF-52 | Mostrar en Inicio únicamente las dos listas y el buscador, sin estadísticas ni gráficas. | Debe | Manual o medición | Revisión manual en la App |
| RF-53 | Ofrecer en Inicio una acción Nuevo pedido, que abre el alta de pedido (PA-08, confirmado). | Debería | Manual o medición | Revisión manual en la App |
| RF-54 | Concentrar toda estadística y gráfica en la pantalla Reportes, con pestañas Ventas, Gastos,… | Debe | Indirecta | `Seccion7_SoloElDuenoVeLosReportes`, Pestañas: revisión manual |
| RF-55 | Permitir elegir el periodo del reporte (día, semana, mes o rango de fechas). | Debe | Directa | `RF55_DiaMesYRango`, `RF55_Semana_VaDeLunesADomingo_ComoElPrototipo` |
| RF-56 | Mostrar para el periodo el total de ingresos, el total de egresos y el saldo, y el resultado… | Debe | Indirecta | `RN11_RN14_RN15_Ventas_IngresosEgresosYSaldo`, `Pantalla04e_Cortes` |
| RF-57 | Mostrar una gráfica de ingresos y egresos por día con la línea de promedio y la marca del me… | Debería | Directa | `RF57_RF59_PromedioMejorYPeorDia_ConLosDatosDelPrototipo`, `RF57_SinIngresos_NoHayMejorDia` |
| RF-58 | Reportar las ventas por producto y por categoría (cantidad e importe), por tipo de cliente,… | Debe | Directa | `RF58_Desgloses_IncluyenVentasACredito` |
| RF-59 | Comparar el periodo elegido contra el periodo anterior y mostrar promedios y los días más fu… | Debería | Directa | `RF57_RF59_PromedioMejorYPeorDia_ConLosDatosDelPrototipo`, `RF59_PeriodoAnterior` |
| RF-60 | Mostrar una utilidad aproximada (ingresos menos gastos) en lenguaje simple, con la leyenda d… | Debería | Indirecta | `RN15_UtilidadAproximada_EsIngresosMenosGastos_ConLeyenda` |
| RF-61 | Mostrar en Reportes una sección de alertas con las diferencias de caja, los descuentos sobre… | Debería | Indirecta | `D92_Alerta_GastoFueraDeLoHabitual`, `RF62_Descuentos_PorCajero_YRechazados` |
| RF-62 | Reportar los descuentos otorgados por empleado y por cliente. | Debería | Directa | `RF62_Descuentos_PorCajero_YRechazados` |
| RF-63 | Exportar cualquier reporte a Excel o PDF e imprimirlo. | Debería | Directa | `RF63_ExportarAExcel_EImprimirResumen` |
| RF-64 | Mostrar una barra de navegación superior fija con las opciones Inicio, Ventas, Clientes, Gas… | Debe | Manual o medición | Revisión manual en la App |
| RF-65 | Generar respaldos automáticos locales y permitir respaldos manuales a una memoria USB o disc… | Debe | Directa | `RF65_RespaldoEnMemoria_YRestaurar_P08_GuardaLoActualAntes`, `RF65_Respaldar_Revisar_YRestaurar_DevuelveLosDatosDelRespaldo`, `RF65_UnArchivoQueNoEsRespaldo_NoSeAcepta` |
| RF-66 | Permitir cargar el logo del negocio desde Ajustes y mostrarlo como fondo de todas las pantal… | Debe | Directa | `RF66_Logo_SoloPngOJpgDeHasta2MB` |
| RF-67 | Permitir al Dueño configurar el nombre del negocio, el límite de descuento, el umbral de Por… | Debe | Directa | `RF67_GuardarReglasTicketYMontosRapidos`, `D115_AcomodoDelTicket_SoloDueno_SeGuarda_YQuedaEnLaBitacora` |
| RF-68 | Incluir una pantalla de ayuda que explique qué datos se guardan, dónde y quién los ve, sin p… | Debe | Directa | `RF68_RNF27_QueDatosGuarda_DiceQueDondeYQuien_SinPrometerOcultarNada` |
| RF-69 | Permitir al Dueño y al Cajero asignar, cambiar o quitar un código de barras opcional a cua… | Por confirmar | Directa | `D109_CodigoDeBarras_CualquieraLoAsigna_KiloOPieza_SinRepetir_YVaALaBitacora`, `D109_Validar_De1A48SinEspacios`, `D109_Validar_MasDe48_NoSirve`, `D109_CualquierUnidad_YSeQuitaConVacio`, `D109_ConCodigo_SiPuedeCambiarDeUnidad`, `D100_CodigoQueNadieTiene_DiceQueHacer` |
| RF-70 | Capturar los renglones de Ventas y Pedidos con un campo Código de barras y el botón Buscar… | Por confirmar | Directa | `D110_EscanearPorPieza_AgregaUna_YElSegundoSumaAlMismoRenglon`, `D110_EscanearPorKilo_NoAgrega_PideLaCantidadConElPrecioDelCliente`, `D110_Estimar_ValidaLaCantidad_YCalculaElImporte_SinAgregar`, `D110_CatalogoParaCliente_PreciosDeSuTipo_YCategoria`, revisión manual M-13 a M-16 |
| RF-71 | Permitir solo al Dueño configurar una báscula por puerto serie (puerto o Sin báscula, veloc… | Por confirmar | Directa | `D111_Configurar_SoloDueno_VelocidadDeLaLista_YQuedaEnLaBitacora`, `D111_Probar_ConLosDatosSinGuardar`, `D111_ConPuerto_PesaYAvisaLosProblemas`, `D111_SinPuertoEnAjustes_NoHayBascula`, `D111_Interpretar_FormatosComunes`, revisión manual M-17; sin báscula real (Q-41) |
| RNF-01 | Responder a cada acción de la pantalla de Ventas (agregar renglón, cambiar cliente, cobrar)… | — | Manual o medición | Medición con herramientas/medir.ps1 (docs/prueba-de-concepto.md); falta el equipo real |
| RNF-02 | Permitir que el tiempo promedio por venta en hora pico sea menor o igual al tiempo medido co… | — | Sin verificar | Requiere la línea base con libreta (PA-10) |
| RNF-03 | Mostrar la pantalla Inicio en un máximo de 30 segundos después de abrir la aplicación en un… | — | Manual o medición | Medición con herramientas/medir.ps1; falta el equipo real |
| RNF-04 | Almacenar los PIN y contraseñas de forma no reversible, sin guardarlos en texto legible. | — | Indirecta | `ProtectorPin_NoGuardaElPinEnTexto_YLoVerifica` |
| RNF-05 | Impedir que un usuario con rol Cajero acceda a las funciones reservadas al Dueño según la ta… | — | Indirecta | `Permisos_CadaPermisoTieneRegla`, Seccion7_* (3 pruebas), RN17_* y RN22_* |
| RNF-06 | Proteger los datos locales de modo que no puedan abrirse desde la aplicación sin haber inici… | — | Indirecta | `SinSesion_NoSeAbreCajaNiSeHaceCorte`, Riesgo: el archivo de datos no está cifrado (auditoría de seguridad, sin cerrar) |
| RNF-07 | Usar lenguaje cotidiano en todas las pantallas y mensajes, sin términos contables especializ… | — | Manual o medición | Revisión manual de textos |
| RNF-08 | Usar texto base de 16 px, texto mínimo de 14 px y botones de al menos 44 px de alto. | — | Manual o medición | Revisión manual; desde D-96 la escala de 80 a 100 % puede dejar tamaños por debajo de los mínimos |
| RNF-09 | Mantener una razón de contraste de al menos 4.5:1 en texto normal y 3:1 en texto grande y el… | — | Directa | `RNF09_ElementoGrafico_AlMenos3`, `RNF09_TextoSecundarioSobreAmarillo_NoAlcanza`, `RNF09_TextoSobreFondo_AlMenos45` |
| RNF-10 | Comunicar cada estado (Atrasado, Hoy, Próximo, Vencida, Por vencer, Al corriente, diferencia… | — | Manual o medición | Revisión manual |
| RNF-11 | Permitir registrar una venta de tres renglones usando solo teclado, sin necesidad de usar el… | — | Manual o medición | Revisión manual |
| RNF-12 | Permitir que un usuario nuevo registre una venta simple después de una demostración de 10 mi… | — | Sin verificar | Requiere prueba con un usuario nuevo |
| RNF-13 | Revisarse con las 10 heurísticas de Nielsen mediante una evaluación heurística de 2 o 3 revi… | — | Sin verificar | Evaluación heurística pendiente |
| RNF-14 | Incluir la fuente tipográfica con la aplicación, sin depender de internet, previa verificaci… | — | Manual o medición | Inspección: fuente incluida y licencia verificada (D-10) |
| RNF-15 | Funcionar completamente sin conexión a internet. | — | Indirecta | ReglasDeCapasTests.* (sin bibliotecas de red), Inspección: sin llamadas a internet |
| RNF-16 | Conservar todas las ventas ya cobradas si la computadora se apaga de forma inesperada y debe… | — | Indirecta | `D18_LaBaseQuedaEnModoWal`, `RN07_SiLaVentaNoSeGuarda_ElContadorNoAvanza`, `VentaT0123_SeGuardaYSeLeeIgual` |
| RNF-17 | Restaurar la información completa en otra computadora a partir de un respaldo. | — | Indirecta | `RF65_Respaldar_Revisar_YRestaurar_DevuelveLosDatosDelRespaldo`, `RF65_RespaldoEnMemoria_YRestaurar_P08_GuardaLoActualAntes` |
| RNF-18 | Ejecutarse en Windows 10 o superior (supuesto aceptado, PA-11). | — | Manual o medición | Probada en Windows 11; Windows 10 sin probar |
| RNF-19 | Funcionar con fluidez en una computadora de gama media-baja; los mínimos de procesador, memo… | — | Manual o medición | Medición con herramientas/medir.ps1; falta el equipo real |
| RNF-20 | Separar presentación, lógica de aplicación, dominio y almacenamiento, de modo que las reglas… | — | Indirecta | ReglasDeCapasTests.* (3 pruebas, una por capa) |
| RNF-21 | Aislar la fuente del peso detrás de una interfaz reemplazable, para cambiar de báscula sin r… | — | Indirecta | D111_* (BasculaTests y BasculaSerialTests: báscula serie detrás de IFuentePeso), Sin báscula real (Q-41) |
| RNF-22 | Definir los colores como recursos con nombre de rol y las pantallas deberán usar solo esos n… | — | Manual o medición | Inspección de código: Tokens.xaml |
| RNF-23 | Calcular y almacenar los importes con aritmética decimal exacta, sin errores de redondeo por… | — | Indirecta | Dinero_*, Cantidad_* y RN02_* (redondeo comercial con decimal) |
| RNF-24 | Almacenar las fechas y horas en UTC y mostrarlas en hora local. | — | Indirecta | `RelojSistema_ConvierteAHoraDelCentroDeMexico`, `Registrar_TomaLaFechaDelRelojYElUsuarioDeLaSesion` |
| RNF-25 | Impedir editar o borrar los registros de la bitácora. | — | Directa | `RNF25_Bitacora_NoSeEditaNiSeBorra` |
| RNF-26 | Generar un respaldo antes de actualizar la estructura de datos al instalar una versión nueva. | — | Directa | `RNF26_ConDatosYMigracionPendiente_RespaldaAntesDeMigrar` |
| RNF-27 | Explicar al Dueño, antes de la primera captura, qué datos se guardan, dónde y quién los ve,… | — | Directa | `RF68_RNF27_QueDatosGuarda_DiceQueDondeYQuien_SinPrometerOcultarNada` |
| RN-01 | Precio del renglón: el precio por unidad (kilo o pieza) es, en orden de prioridad, (1) el pr… | — | Directa | `RN01_PreciosPorTipo_ListaPropiaYPorcentaje`, `RN01_CatalogoParaVenta_MuestraElPrecioDelClienteDeLaVenta`, `RN01_PrecioEspecialDelCliente_GanaSobreLaLista`, `RN01_SinClienteNiTipo_UsaPrecioNormal` y 6 más |
| RN-02 | Importe del renglón = cantidad × precio por unidad, con redondeo comercial al centavo (PA-06). | — | Directa | `RN02_Importe_0333KgPor175_RedondeaAlCentavo`, `RN02_Importe_EnPiezas`, `RN02_Importe_MedioCentavo_SubeAlSiguienteCentavo` |
| RN-03 | Total de la venta = suma de importes de los renglones menos el descuento. | — | Directa | `RN03_Total_EsSumaDeImportesMenosDescuento` |
| RN-04 | Un descuento mayor que el límite configurado (10 % por defecto, PA-07) solo se aplica con la… | — | Directa | `RN04_DescuentoJustoEnElLimite_NoPidePin`, `RN04_DescuentoSobreElLimite_PidePinDelDueno_YQuedaEnBitacora`, `RN04_DescuentoArribaDelLimite_RequiereAutorizacion`, `RN04_DescuentoJustoEnElLimite_NoRequiereAutorizacion` y 4 más |
| RN-05 | Una venta a crédito exige un cliente registrado. | — | Directa | `RN05_CreditoSinCliente_NoSeCobra`, `RN05_VentaACreditoConClienteDeBaja_Falla`, `RN05_VentaACreditoQuePasaElLimite_RequiereAutorizacion`, `RN05_VentaACreditoSinCliente_Falla` |
| RN-06 | Una venta cobrada no se borra; solo puede pasar a Cancelada con motivo y autorización del Du… | — | Directa | `RN06_CancelarVentaCobrada_PidePinDelDueno`, `RN06_VentaCobrada_NoAceptaCambios`, `RN06_VentaCobrada_SoloPasaACanceladaConMotivoYAutorizacion`, `RN06_VentaNoTieneMetodoParaBorrar` y 1 más |
| RN-07 | Los folios de venta (T-0000) y de pedido (P-0000) son consecutivos, únicos y no se reutilizan. | — | Directa | `RN07_SiElCobroNoProcede_ElFolioNoSeConsume`, `RN07_FoliosSonConsecutivosYNoSeReutilizan`, `RN07_SeriesDeTicketYPedidoSonIndependientes`, `RN07_FolioRepetido_LoRechazaLaBase` y 2 más |
| RN-08 | Un pedido pendiente es Atrasado si su fecha y hora de entrega ya pasaron, Hoy si su entrega… | — | Directa | `RN08_PendientesClasificados_PorEntrega`, `RN08_EntregaDeHoyConHoraPasada_EsAtrasado`, `RN08_EntregaDeHoyMasTarde_EsHoy`, `RN08_EntregaDeManana_EsProximo` y 1 más |
| RN-09 | Una cuenta por cobrar es Vencida si pasó su fecha de vencimiento, Por vencer si faltan menos… | — | Directa | `RN09_ClasificacionSegunDiasQueFaltan_ConUmbral3`, `RN09_VencimientoEsFechaDeVentaMasPlazo` |
| RN-10 | Efectivo esperado del turno = fondo inicial + ventas en efectivo + abonos en efectivo + otro… | — | Directa | `RN10_CerrarTurno_GuardaDiferencia`, `RN10_EfectivoEsperado_ConTodosLosMovimientos`, `RN10_EfectivoEsperado_CorteDeAna` |
| RN-11 | Ingresos del periodo = ventas cobradas (contado, tarjeta, transferencia) + abonos de cliente… | — | Directa | `RN11_RN14_RN15_Ventas_IngresosEgresosYSaldo`, `RN11_VentaACredito_NoEsIngresoHastaQueSeAbona` |
| RN-12 | La cantidad es mayor que cero; en kilos tiene hasta tres decimales y no supera el máximo con… | — | Directa | `RN12_CantidadInvalida_NoSeAgrega_YProductoInactivoTampoco`, `RN12_CantidadCeroONegativa_Falla`, `RN12_ElMaximoDeKilosNoAplicaAPiezas`, `RN12_KilosArribaDelMaximo_Falla` y 4 más |
| RN-13 | El sistema no controla inventario ni existencias; los kilos y las piezas son solo estadístic… | — | Directa | `RN13_EstadoDeLaVenta_SumaKilosYPiezas`, `RN13_ProductoNoLlevaExistencias` |
| RN-14 | Los retiros del dueño no son gastos del negocio ni reducen la utilidad aproximada. | — | Directa | `RF41_RN14_RetiroYOtroIngreso_SoloElDueno_EnElTurnoDeLaCaja_NoSonGastos`, `RN11_RN14_RN15_Ventas_IngresosEgresosYSaldo`, `RN14_RetirosDelDueno_NoSonGastosNiBajanLaUtilidad` |
| RN-15 | Utilidad aproximada = ingresos − gastos (incluidas las compras a proveedores); no sustituye… | — | Directa | `RN11_RN14_RN15_Ventas_IngresosEgresosYSaldo`, `RN15_UtilidadAproximada_EsIngresosMenosGastos_ConLeyenda` |
| RN-16 | El buscador de Inicio ignora mayúsculas y acentos y acepta coincidencia parcial; "121" encue… | — | Directa | `RN16_BuscadorBuscaEnVariosCamposAlaVez`, `RN16_BuscadorIgnoraMayusculasYAcentosYAceptaParciales`, `RN16_ConsultaVacia_MuestraTodo` |
| RN-17 | Un Cajero solo abre y cierra su propio turno y no ve los turnos anteriores; el Dueño puede v… | — | Directa | `RN17_CadaQuienHaceElCorteDeSuTurno`, `RN17_CajeroVeSoloSuTurnoAbierto`, `RN17_DuenoVeTodosLosTurnos`, `RN17_UnCajeroSoloCierraSuTurno` |
| RN-18 | Un abono se aplica primero al ticket con saldo más antiguo; lo que sobra pasa al siguiente t… | — | Directa | `RN18_VistaDelAbono_ComoElPrototipo`, `RN18_AbonoCeroOACredito_Falla`, `RN18_Abono_VaPrimeroAlTicketMasAntiguo`, `RN18_LoQueSobraDelUltimoTicket_QuedaComoSaldoAFavor` y 3 más |
| RN-19 | El precio de cada renglón de un pedido se fija al capturarlo, según RN-01, y se conserva al… | — | Directa | `RN19_P01_AlEditar_LosRenglonesConservanSuPrecio_YLosNuevosUsanElDeHoy`, `RN19_PrecioDelPedidoSeConservaAunqueCambieElCatalogo` |
| RN-20 | Un cliente solo se da de baja si su saldo es $0.00 y no tiene pedidos pendientes; un cliente… | — | Directa | `RN20_Baja_SoloSinSaldo_SoloElDueno_YSeReactiva`, `RN20_ConPedidoPendiente_NoSeDaDeBaja`, `RN20_ClienteConPedidosPendientes_NoSeDaDeBaja`, `RN20_ClienteConSaldoAFavor_NoSeDaDeBaja` y 2 más |
| RN-21 | Cada producto pertenece a exactamente una categoría; una categoría con productos no puede el… | — | Directa | `RN21_CategoriaConProductos_NoSeElimina_YVaciaSi`, `RN21_CategoriaConProductos_NoSeElimina`, `RN21_ProductoTieneUnaSolaCategoria` |
| RN-22 | Solo el Dueño fija o cambia el límite de crédito, el plazo de pago y los precios especiales… | — | Directa | `RF12_RN22_CajeroDaDeAltaYEdita_PeroNoCambiaElCredito`, `RN22_SoloElDuenoCambiaCreditoYPreciosEspeciales` |
| P-01 | Al editar un pedido, un renglón nuevo usa el precio vigente del día. Los existentes conserva… | Provisional | Directa | `RN19_P01_AlEditar_LosRenglonesConservanSuPrecio_YLosNuevosUsanElDeHoy`, `P01_EditarPedido_RenglonNuevoUsaPrecioVigente_YExistentesConservanElSuyo`, `P01_PedidoSurtidoOCancelado_NoSeEdita` |
| P-02 | Al surtir un pedido se puede ajustar la cantidad; el precio por unidad sigue siendo el del p… | Provisional | Directa | `RF33_P02_Surtir_ConPreciosDelPedido_AjustandoCantidad_YQuedaSurtido`, `P02_SurtirConCantidadAjustada_UsaElPrecioDelPedido` |
| P-03 | El ajuste de precios por porcentaje solo cambia el precio normal. Los tipos en porcentaje se… | Provisional | Directa | `P03_AjustePorPorcentaje_SoloCambiaPrecioNormal_YDejaHistorial`, `P03_AjustePorPorcentaje_SoloCambiaPrecioNormal`, `P03_AjusteQueDejariaPrecioEnCero_Falla` |
| P-04 | Un cambio en un tipo de cliente aplica solo a ventas nuevas. | Provisional | Directa | `P04_CambiarTipoDeCliente_NoAlteraVentasEnCaptura`, `P04_CambioEnTipoDeCliente_SoloAplicaAVentasNuevas` |
| P-05 | Un gasto recurrente no se registra solo: se confirma al pagarlo, con el monto real. | Provisional | Directa | `RF46_P05_Recurrentes_SoloElDueno_SeAvisanYSePaganConElMontoReal`, `P05_AlPagarlo_AvanzaElSiguientePago_YElGastoLlevaProveedor`, `P05_GastoRecurrente_SeConfirmaAlPagarConElMontoReal` |
| P-06 | Restablecer el PIN de otro usuario pide el PIN del Dueño. | Provisional | Directa | `P06_RestablecerPin_PideElPinDelDueno`, `P06_RestablecerPin_PideAutorizacionDelDueno` |
| P-07 | No se puede desactivar a un usuario con turno abierto. | Provisional | Directa | `P07_D86_Desactivar_NoConTurnoAbierto_NiAUnoMismo_NiAlUltimoDueno`, `P07_UsuarioConTurnoAbierto_NoSeDesactiva` |
| P-08 | Antes de restaurar un respaldo se guarda una copia de lo actual. | Provisional | Directa | `RF65_RespaldoEnMemoria_YRestaurar_P08_GuardaLoActualAntes` |
| P-09 | Si la impresora falla, la venta queda guardada y el ticket se reimprime después (F9). | Provisional | Directa | `P09_F9_ReimprimeLaUltimaVentaDeQuienTieneLaSesion`, `P09_SiLaImpresoraFalla_LaVentaQuedaGuardada_YSeReimprime` |
| P-10 | Si el efectivo contado no coincide con el esperado, el turno no se cierra sin escribir qué p… | Provisional | Directa | `P10_CorteQueCuadra_NoPideMotivo`, `P10_CorteQueNoCuadra_PideMotivo`, `P10_CorteQueSobra_TambienPideMotivo` |
| P-11 | En el acomodo del ticket (D-115), el folio, los productos con su importe y el TOTAL siempre se imprimen. | Provisional | Directa | `P11_FolioProductosYTotal_NoSePuedenOcultar` |

## 10. Reporte de ejecución

| Dato | Valor |
|---|---|
| Fecha | 2026-11-30 |
| Versión probada | Rama `2.0` después de `b158b82`, con el acomodo del ticket (D-115) todavía sin commit |
| Comando | `dotnet test` |
| Resultado | **380 de 380 correctas**, 0 fallidas, 0 omitidas |

| Fecha | Dominio | Aplicación | Infraestructura | Total | Resultado | Cambio |
|---|---|---|---|---|---|---|
| 2026-11-25 11:23 | 165 | 118 | 25 | 308 | Todas correctas | Primera versión del plan |
| 2026-11-25 12:05 | 165 | 121 | 53 | 339 | Todas correctas | Brechas RF-15, RF-47, RF-68, RNF-27 y RNF-09 |
| 2026-11-26 | 177 | 127 | 67 | 371 | Todas correctas | Versión 2: código de barras para todo producto (D-109), captura nueva (D-110) y báscula serie (D-111) |
| 2026-11-30 | 182 | 128 | 70 | 380 | Todas correctas | Acomodo del ticket (D-115, P-11) |

**Revisión manual (sección 7):**

| Fecha | Punto | Quién revisó | Resultado |
|---|---|---|---|
| 2026-11-23 a 2026-11-25 | M-03, M-08, M-09 | Asistente, durante el desarrollo | Cumple |
| 2026-11-25 | M-11 Repetir última compra | Usuario (Enrique), con datos de prueba | Cumple |
| 2026-11-25 | M-12 ¿Qué datos guarda? | Usuario (Enrique), con datos de prueba | Cumple |
| 2026-11-26 | M-14 búsqueda (F3, pestañas, 3 columnas, Enter) y M-15 sin báscula (aviso, importe estimado, Enter agrega) | Asistente, con datos de prueba | Cumple |
| 2026-11-26 | M-16 Pedidos (código, búsqueda con precios del cliente y cantidad) y M-17 Ajustes → Báscula (sin báscula real) | Usuario (Enrique), con datos de prueba | Cumple |
| 2026-11-30 | M-18 Acomodo del ticket (orden, casillas, vista previa, guardar y volver a abrir), sin impresora real | Asistente, con datos de prueba | Cumple |

Pendientes de registrar: M-01, M-02, M-04, M-05, M-06, M-07 y M-13.

**Rendimiento:** los resultados de referencia, medidos en el equipo de desarrollo, están en
`docs/prueba-de-concepto.md`. La versión 2 se midió con volumen (2 años, 58,308 ventas) el 2026-11-26 con 8 hilos,
2 núcleos y 1 núcleo: todo cumple (respuesta de Ventas de 0.06 a 0.51 s, Reportes de un mes hasta 0.76 s, arranque
hasta 6.6 s). Falta repetirlo en el equipo real de la carnicería y con la báscula real.

Cada ejecución nueva se agrega aquí como una fila más, con su fecha, sin borrar las anteriores.

## 11. Correspondencia con MoProSoft e ISO/IEC 29110

| Lo que piden las normas | Dónde está en este proyecto | Estado |
|---|---|---|
| Plan de pruebas (alcance, estrategia, entorno, criterios) | Este documento, secciones 1 a 6 | Hecho |
| Casos y procedimientos de prueba | Pruebas xUnit en `tests/` y lista manual de la sección 7; comandos en la sección 8 | Hecho (manual sin registro) |
| Registro de trazabilidad requisito → prueba | Sección 9 | Hecho; se regenera con los nombres de las pruebas |
| Reporte de pruebas | Sección 10 | Hecho para las automáticas |
| Pruebas de integración y de sistema | Proyectos de Aplicación e Infraestructura; sección 7 | Parcial: el sistema solo con revisión manual |
| Validación con el cliente (aceptación) | — | **Pendiente** (puerta G1 del SRS) |
| Registro de decisiones y cambios a requisitos | `docs/decisiones.md` y `docs/pendientes.md` | Hecho |
| Control de versiones de los productos | Git: rama `master` (versión 1) y rama `2.0` (versión 2); cada documento lleva su bloque de control | Hecho desde el 2026-11-26; lo anterior no está en Git |

Los demás productos de trabajo (requisitos, diseño, guía de operación, manual de usuario, plan de proyecto y aceptación) y su estado están en el índice `docs/README.md`.

## 12. Brechas y riesgos

**Requisitos sin verificar (3):** los tres necesitan personas, no código.

| ID | Qué falta |
|---|---|
| RNF-02 | Tiempo por venta contra la libreta: necesita la línea base (PA-10) |
| RNF-12 | Venta de un usuario nuevo tras 10 minutos de demostración: necesita usuarios reales |
| RNF-13 | Evaluación heurística de Nielsen con 2 o 3 revisores: pendiente |

**Brechas cerradas el 2026-11-25:**

| ID | Cómo se cerró |
|---|---|
| RF-15 | Se agregó "Repetir última compra" en Ventas (D-102), con la prueba `RF15_RepetirUltimaCompra_MismasCantidades_PreciosDeHoy_YOmiteLoQueYaNoSeVende` |
| RF-47 | Prueba `RF47_RF45_ComprobanteYProveedor_SeGuardanConElGasto_YVanALaBitacora` |
| RF-68 y RNF-27 | Ajustes ya tenía la tarjeta "Tus datos" (la versión 1.0 de este plan no la encontró), pero no decía dónde está el archivo ni quién ve qué, y solo se veía con sesión iniciada. Se agregó la ventana "¿Qué datos guarda este programa?", que se abre desde el inicio de sesión y desde Ajustes (D-103), con la prueba `RF68_RNF27_QueDatosGuarda_DiceQueDondeYQuien_SinPrometerOcultarNada` |
| RNF-09 | 28 pruebas de contraste con la fórmula de WCAG 2.x que leen `Tokens.xaml` (`ContrasteTests`). Encontraron un caso: el texto gris secundario sobre amarillo da 4.49:1, menos de 4.5:1. Estaba en el encabezado de la tabla del Catálogo y se cambió a texto negro. Falta medir el texto encima del logo de fondo, que depende de la imagen de cada negocio |

**Riesgos que las pruebas actuales no cubren:**
- **Hardware real:** el ticket, el cajón (Q-34), el lector de código de barras (Q-40) y la báscula por puerto serie
  (Q-41) solo se probaron sin el equipo físico. El protocolo de la báscula se supuso con el formato más común.
- **Reglas sin validar en campo:** el SRS v1.4 no se ha revisado con el carnicero real; las reglas P-01 a P-10 y
  Q-39 siguen provisionales y sus pruebas cambiarán con ellas.
- **Seguridad:** la auditoría de seguridad que está en curso dejó hallazgos por validar, entre ellos el descuento
  que no se vuelve a revisar al quitar renglones, el PIN sin límite de intentos, la restauración que acepta
  cualquier archivo SQLite y el archivo de datos sin cifrar (relacionado con RNF-06). Cuando se corrijan, cada uno
  debe llevar su prueba.
- **Interfaz:** no hay pruebas automáticas de pantallas; dependen de la revisión manual.
- **Cobertura de código:** no se mide.

## 13. Mantenimiento de este plan

- Al agregar o cambiar una regla, la prueba lleva su identificador en el nombre (sección 4).
- Antes de cada entrega se corre `dotnet test`, se agrega una fila al reporte (sección 10) y se regenera la matriz
  (sección 9).
- Una brecha de la sección 12 se quita solo cuando tiene prueba o revisión registrada.
