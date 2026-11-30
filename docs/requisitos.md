# Requisitos (resumen del SRS v1.4)

| Dato | Valor |
|---|---|
| Identificador | POS-REQ |
| Versión del documento | 1.4 (resumen del SRS v1.4: versiones 1.0 y 2 del sistema) |
| Fecha | 2026-11-30 |
| Autor | Enrique Xavier Marin Feliciano |
| Estado | Vigente; **sin validar en campo** (puerta G1 pendiente) |
| Producto de trabajo | Especificación de requisitos (resumen) (MoProSoft / ISO/IEC 29110; índice en `README.md`) |

Antes del 2026-11-26 el proyecto no estaba en Git; desde esa fecha el historial detallado de cada cambio está en Git (`git log -- <archivo>`).

Resumen para consulta rápida. El documento completo está en `SRS_POS_Carniceria_Princesa_v1.4.docx`. Prioridad: Debe / Debería / Podría.

## Objetivos

- **OBJ-01** Saber cuánto dinero entra y sale del negocio y en qué se va, sin frenar el despacho.
- **OBJ-02** Registrar cada venta por producto, con el precio que corresponde al tipo de cliente, tan rápido como con la libreta.
- **OBJ-03** Reducir fugas de dinero mediante control de descuentos, cancelaciones y diferencias de caja.
- **OBJ-04** Ordenar los pedidos y las cuentas por cobrar de los clientes de negocio (taquerías, fondas).
- **OBJ-05** Operar sin internet, con datos protegidos y con respaldo local.
- **OBJ-06** Contar con una solución configurable y replicable en otras carnicerías de Colima.
- **OBJ-07** Ganar la confianza del dueño: uso sencillo, incorporación en minutos y transparencia sobre los datos.

## Requisitos funcionales

### Módulo A. Acceso, usuarios y bitácora

| ID | Requisito | Prioridad |
|---|---|---|
| RF-01 | Solicitar usuario y PIN o contraseña antes de permitir el acceso a cualquier pantalla. | Debe |
| RF-02 | Distinguir dos roles, Dueño y Cajero, y limitar las funciones según el rol conforme a la tabla de permisos de la sección 2.3. | Debe |
| RF-03 | Permitir al Dueño crear usuarios, desactivarlos y restablecer su PIN o contraseña. | Debe |
| RF-04 | Registrar en una bitácora de solo agregar el usuario, la acción, la fecha y la hora de cada cancelación, descuento, precio manual, cambio de precio, corrección, apertura y corte de caja, baja o reactivación de clientes, cambio de límite de crédito o plazo, y respaldo. | Debe |

### Módulo B. Catálogo de productos, categorías y precios

| ID | Requisito | Prioridad |
|---|---|---|
| RF-05 | Permitir al Dueño crear, editar y activar o desactivar productos con nombre, categoría, unidad de venta (kilo o pieza) y precio normal por unidad. | Debe |
| RF-06 | Permitir al Dueño crear, renombrar y ordenar las categorías de producto (por ejemplo Res, Cerdo, Pollo, Salchichonería y Empaquetados) y eliminar solo las categorías que no tengan productos (RN-21). | Debe |
| RF-07 | Conservar el historial de cambios de precio de cada producto con fecha, usuario, precio anterior y precio nuevo. | Debe |
| RF-08 | Ofrecer, en la configuración inicial, una plantilla editable de categorías y productos habituales de Colima (categorías Res, Cerdo, Pollo, Salchichonería y Empaquetados; productos como chamorro, espinazo, pata, cecina, vísceras y carne molida). | Debería |
| RF-09 | Mostrar, en la ventana "Buscar producto" (F3) de Ventas y Pedidos, pestañas por categoría con los productos en tres columnas (nombre, categoría y precio del cliente, RN-01): ★ Favoritos primero, con los más vendidos en orden descendente (ver Q-44), una pestaña con todos y después las categorías en el orden que fije el Dueño; lo que se escriba busca en todo el catálogo (RN-16). | Debería |
| RF-10 | Permitir ajustar los precios de varios productos por porcentaje y generar una lista de precios imprimible. | Podría |

### Módulo C. Clientes y tipos de cliente

| ID | Requisito | Prioridad |
|---|---|---|
| RF-11 | Permitir al Dueño configurar tipos de cliente (por ejemplo precio normal, taquería, fondita), cada uno con una lista de precios propia o con un porcentaje de descuento sobre el precio normal. | Debe |
| RF-12 | Permitir al Dueño y al Cajero registrar y editar clientes con nombre, tipo de cliente y teléfono, y solo al Dueño fijar o cambiar el límite de crédito y el plazo de pago (RN-22). | Debe |
| RF-13 | Permitir solo al Dueño dar de baja un cliente cuyo saldo sea $0.00 y que no tenga pedidos pendientes (RN-20), conservar su historial y volver a activarlo cuando se requiera. | Debe |
| RF-14 | Permitir solo al Dueño fijar un precio especial por cliente y por producto, que prevalezca sobre la lista de su tipo de cliente (RN-22). | Debería |
| RF-15 | Permitir cargar en una venta nueva los renglones de la última compra de un cliente. | Debería |

### Módulo D. Ventas

| ID | Requisito | Prioridad |
|---|---|---|
| RF-16 | Registrar cada venta de mostrador en el momento de la venta, con uno o más renglones de producto, cantidad (kilos o piezas), precio por unidad e importe. | Debe |
| RF-17 | Permitir seleccionar el cliente o el tipo de cliente al iniciar la venta y proponer el precio de cada producto según la regla RN-01. | Debe |
| RF-18 | Capturar la cantidad en una ventana que muestre el importe estimado: en kilos, con hasta tres decimales, tomada de la báscula si hay una (RF-71) o escrita; en piezas, como número entero; y rechazar cantidades iguales o menores que cero, con decimales en productos por pieza o mayores que el máximo configurado (RN-12). | Debe |
| RF-19 | Permitir aplicar un descuento a la venta, por porcentaje o por monto, con motivo, y exigir la autorización del Dueño cuando exceda el límite configurado. | Debe |
| RF-20 | Permitir cambiar manualmente el precio de un renglón solo a un usuario con permiso, dejando registro en la bitácora. | Debería |
| RF-21 | Registrar la forma de pago de la venta (efectivo, tarjeta, transferencia o crédito) y exigir un cliente registrado cuando el pago sea a crédito. | Debe |
| RF-22 | Asignar a cada venta cobrada un folio consecutivo único con el formato T-0000. | Debe |
| RF-23 | Permitir quitar o corregir un renglón antes de cobrar, sin autorización. | Debe |
| RF-24 | Exigir motivo y autorización del Dueño para cancelar una venta ya cobrada, conservar la venta con estado Cancelada y registrarlo en la bitácora. | Debe |
| RF-25 | Guardar cada venta cobrada de forma inmediata en el almacenamiento local. | Debe |
| RF-26 | Ofrecer atajos de teclado visibles en pantalla para las acciones frecuentes de venta (F1 Nueva venta, F2 Cambiar cliente, F3 Buscar producto, F5 Descuento, F9 Ticket, F12 Cobrar, Supr Quitar renglón, Enter Agregar) y un botón equivalente para cada una. | Debería |
| RF-27 | Mostrar en la pantalla de Ventas una barra de estado con el folio de la venta, la hora de apertura de la caja y el estado del respaldo del día. | Debería |

### Módulo E. Ticket

| ID | Requisito | Prioridad |
|---|---|---|
| RF-28 | Imprimir un ticket con folio al cobrar una venta, cuando el negocio tenga impresora. | Debería |
| RF-29 | Informar con un mensaje claro cuando la impresión falle y permitir reintentar sin perder la venta. | Debería |

### Módulo F. Pedidos de clientes

| ID | Requisito | Prioridad |
|---|---|---|
| RF-30 | Permitir crear un pedido de un cliente con renglones de producto y cantidad, fecha y hora de entrega, fijar el precio de cada renglón con el vigente al capturarlo (RN-19) y asignarle un folio propio con el formato P-0000. | Debe |
| RF-31 | Permitir editar y cancelar un pedido pendiente. | Debe |
| RF-32 | Clasificar cada pedido pendiente como Atrasado, Hoy o Próximo según la regla RN-08. | Debe |
| RF-33 | Permitir surtir un pedido cargando sus renglones, con los precios fijados al capturarlo, en la pantalla de Ventas y, al cobrar, vincular el ticket generado al pedido y marcarlo como Surtido. | Debería |

### Módulo G. Cuentas por cobrar

| ID | Requisito | Prioridad |
|---|---|---|
| RF-34 | Generar un saldo por cobrar ligado al cliente cuando una venta se cobre a crédito. | Debe |
| RF-35 | Registrar abonos de un cliente con monto, forma de pago, fecha y usuario, y reducir su saldo aplicando el abono primero al ticket con saldo más antiguo (RN-18). | Debe |
| RF-36 | Advertir y exigir la autorización del Dueño cuando una venta a crédito haga que el saldo del cliente supere su límite de crédito. | Debería |
| RF-37 | Clasificar cada cuenta por cobrar como Al corriente, Por vencer o Vencida según la regla RN-09. | Debe |
| RF-38 | Generar un estado de cuenta imprimible por cliente con saldo, movimientos e historial de abonos. | Debe |

### Módulo H. Caja (apertura y corte)

| ID | Requisito | Prioridad |
|---|---|---|
| RF-39 | Mostrar, inmediatamente después de iniciar sesión y cuando el usuario no tenga un turno abierto, una ventana para capturar el fondo inicial y abrir la caja, registrando la fecha, la hora y el usuario; la ventana deberá permitir cerrar sesión sin abrir caja. | Debe |
| RF-40 | Realizar el corte de caja del turno en la pantalla Corte, comparando el efectivo esperado (RN-10) con el efectivo contado, registrar la diferencia y al responsable y cerrar la sesión al terminar el turno. | Debe |
| RF-41 | Permitir solo al Dueño registrar, en la pestaña Retiros y otros ingresos de la pantalla Gastos, los retiros de efectivo del dueño por separado de los gastos del negocio. | Debería |
| RF-42 | Permitir solo al Dueño registrar, en la misma pestaña, otros ingresos de efectivo distintos de las ventas y los abonos. | Podría |

### Módulo I. Gastos

| ID | Requisito | Prioridad |
|---|---|---|
| RF-43 | Permitir al Dueño y al Cajero registrar cada gasto con categoría, monto, forma de pago, fecha, responsable y nota. | Debe |
| RF-44 | Ofrecer categorías de gasto editables, inicialmente: compra de carne, sueldos, renta o cuota del local, servicios, hielo y refrigeración, empaques, mantenimiento, transporte y otros. | Debe |
| RF-45 | Registrar las compras a proveedores como gasto indicando el nombre del proveedor. | Debe |
| RF-46 | Permitir definir gastos recurrentes (renta, servicios, sueldos) y mostrar un recordatorio dentro del sistema cuando se acerque su fecha. | Debería |
| RF-47 | Permitir anotar el número de comprobante de un gasto. | Podría |

### Módulo J. Inicio

| ID | Requisito | Prioridad |
|---|---|---|
| RF-48 | Mostrar como primera pantalla, Inicio, la lista de pedidos pendientes con cliente, folio, detalle de productos y cantidades, fecha y hora de entrega, estado y total. | Debe |
| RF-49 | Mostrar en Inicio la lista de cuentas por cobrar con cliente, folio de ticket, vencimiento, saldo y estado (el prototipo ya usa el rótulo "Cuentas por cobrar"). | Debe |
| RF-50 | Ofrecer en Inicio un buscador único que filtre a la vez ambas listas por cliente o por folio, sin distinguir mayúsculas ni acentos y por coincidencia parcial, con botón Limpiar y mensaje cuando no haya coincidencias. | Debe |
| RF-51 | Ofrecer en Inicio las acciones Surtir, para pedidos, y Abonar, para cuentas por cobrar, sobre cada elemento de la lista. | Debería |
| RF-52 | Mostrar en Inicio únicamente las dos listas y el buscador, sin estadísticas ni gráficas. | Debe |
| RF-53 | Ofrecer en Inicio una acción Nuevo pedido, que abre el alta de pedido (PA-08, confirmado). | Debería |

### Módulo K. Reportes

| ID | Requisito | Prioridad |
|---|---|---|
| RF-54 | Concentrar toda estadística y gráfica en la pantalla Reportes, con pestañas Ventas, Gastos, Cuentas por cobrar, Descuentos y Cortes de caja. | Debe |
| RF-55 | Permitir elegir el periodo del reporte (día, semana, mes o rango de fechas). | Debe |
| RF-56 | Mostrar para el periodo el total de ingresos, el total de egresos y el saldo, y el resultado del último corte de caja. | Debe |
| RF-57 | Mostrar una gráfica de ingresos y egresos por día con la línea de promedio y la marca del mejor día. | Debería |
| RF-58 | Reportar las ventas por producto y por categoría (cantidad e importe), por tipo de cliente, por cliente, por empleado y por turno. | Debe |
| RF-59 | Comparar el periodo elegido contra el periodo anterior y mostrar promedios y los días más fuertes y más débiles. | Debería |
| RF-60 | Mostrar una utilidad aproximada (ingresos menos gastos) en lenguaje simple, con la leyenda de que no sustituye a la contabilidad. | Debería |
| RF-61 | Mostrar en Reportes una sección de alertas con las diferencias de caja, los descuentos sobre el límite, las cancelaciones, los gastos fuera de lo habitual, las cuentas vencidas y el respaldo pendiente. | Debería |
| RF-62 | Reportar los descuentos otorgados por empleado y por cliente. | Debería |
| RF-63 | Exportar cualquier reporte a Excel o PDF e imprimirlo. | Debería |

### Módulo L. Navegación, respaldo y configuración

| ID | Requisito | Prioridad |
|---|---|---|
| RF-64 | Mostrar una barra de navegación superior fija con las opciones Inicio, Ventas, Clientes, Gastos, Corte, Reportes, Catálogo y Ajustes, resaltando la opción activa, el cajero y el turno. | Debe |
| RF-65 | Generar respaldos automáticos locales y permitir respaldos manuales a una memoria USB o disco externo, así como restaurar la información desde un respaldo. | Debe |
| RF-66 | Permitir cargar el logo del negocio desde Ajustes y mostrarlo como fondo de todas las pantallas con una opacidad aproximada del 37%, sin impedir la lectura ni recibir clics. | Debe |
| RF-67 | Permitir al Dueño configurar el nombre del negocio, el límite de descuento, el umbral de Por vencer, el máximo de kilos por renglón y los datos del ticket. | Debe |
| RF-68 | Incluir una pantalla de ayuda que explique qué datos se guardan, dónde y quién los ve, sin prometer ocultar información a ninguna autoridad. | Debe |
| RF-69 | Permitir al Dueño y al Cajero asignar, cambiar o quitar un código de barras opcional a cualquier producto (kilo o pieza), de 1 a 48 caracteres sin espacios ni acentos y sin repetirse, con registro en la bitácora; en Catálogo el lector abre el producto con ese código. | Por confirmar (Q-43) |
| RF-70 | Capturar los renglones de Ventas y Pedidos con un campo Código de barras y el botón Buscar producto (F3): el código de un producto por pieza agrega una pieza (o suma una a su renglón) y el de uno por kilo abre la ventana de cantidad; elegir en la búsqueda abre la ventana de cantidad con el importe estimado. | Por confirmar (Q-43) |
| RF-71 | Permitir solo al Dueño configurar una báscula por puerto serie (puerto o Sin báscula, velocidad y comando), probarla sin guardar y registrar el cambio en la bitácora; la ventana de cantidad lee el peso al abrir y con F2, avisa si no es estable o no responde y deja escribir los kilos. | Por confirmar (Q-43) |

## Requisitos no funcionales

| ID | Tipo | Requisito |
|---|---|---|
| RNF-01 | Rendimiento | Responder a cada acción de la pantalla de Ventas (agregar renglón, cambiar cliente, cobrar) en un máximo de 1 segundo en un equipo de gama media-baja. Meta aceptada por el propietario; se verifica con el prototipo cronometrado. |
| RNF-02 | Rendimiento | Permitir que el tiempo promedio por venta en hora pico sea menor o igual al tiempo medido con libreta y calculadora. La meta numérica del tiempo por venta se fijará con la línea base del entregable E-04 (PA-10). |
| RNF-03 | Rendimiento | Mostrar la pantalla Inicio en un máximo de 30 segundos después de abrir la aplicación en un equipo de gama media-baja. Meta aceptada por el propietario; se verifica en la prueba de concepto técnica (E-23). |
| RNF-04 | Seguridad | Almacenar los PIN y contraseñas de forma no reversible, sin guardarlos en texto legible. |
| RNF-05 | Seguridad | Impedir que un usuario con rol Cajero acceda a las funciones reservadas al Dueño según la tabla de la sección 2.3. |
| RNF-06 | Seguridad | Proteger los datos locales de modo que no puedan abrirse desde la aplicación sin haber iniciado sesión. |
| RNF-07 | Usabilidad | Usar lenguaje cotidiano en todas las pantallas y mensajes, sin términos contables especializados. |
| RNF-08 | Usabilidad | Usar texto base de 16 px, texto mínimo de 14 px y botones de al menos 44 px de alto. |
| RNF-09 | Usabilidad | Mantener una razón de contraste de al menos 4.5:1 en texto normal y 3:1 en texto grande y elementos gráficos, incluso sobre las superficies con el logo de fondo. Umbrales tomados de WCAG, pendientes de verificar en la fuente oficial. |
| RNF-10 | Usabilidad | Comunicar cada estado (Atrasado, Hoy, Próximo, Vencida, Por vencer, Al corriente, diferencia de caja) con texto o icono además del color. |
| RNF-11 | Usabilidad | Permitir registrar una venta de tres renglones usando solo teclado, sin necesidad de usar el ratón. |
| RNF-12 | Usabilidad | Permitir que un usuario nuevo registre una venta simple después de una demostración de 10 minutos, sin capacitación formal. |
| RNF-13 | Usabilidad | Revisarse con las 10 heurísticas de Nielsen mediante una evaluación heurística de 2 o 3 revisores antes del piloto. |
| RNF-14 | Usabilidad | Incluir la fuente tipográfica con la aplicación, sin depender de internet, previa verificación de su licencia. |
| RNF-15 | Disponibilidad | Funcionar completamente sin conexión a internet. |
| RNF-16 | Disponibilidad | Conservar todas las ventas ya cobradas si la computadora se apaga de forma inesperada y deberá abrir sin pérdida de datos al volver a encenderla. |
| RNF-17 | Disponibilidad | Restaurar la información completa en otra computadora a partir de un respaldo. |
| RNF-18 | Portabilidad | Ejecutarse en Windows 10 o superior (supuesto aceptado, PA-11). |
| RNF-19 | Portabilidad | Funcionar con fluidez en una computadora de gama media-baja; los mínimos de procesador, memoria y almacenamiento se fijarán en la prueba de concepto (E-23). |
| RNF-20 | Mantenibilidad | Separar presentación, lógica de aplicación, dominio y almacenamiento, de modo que las reglas de precio y de descuento no dependan de las pantallas. |
| RNF-21 | Mantenibilidad | Aislar la fuente del peso detrás de una interfaz reemplazable, para cambiar de báscula sin rehacer la venta. En la versión 1.0 la cantidad se escribe; en la versión 2 se lee de una báscula por puerto serie (RF-71) y, sin báscula, se escribe. |
| RNF-22 | Mantenibilidad | Definir los colores como recursos con nombre de rol y las pantallas deberán usar solo esos nombres. |
| RNF-23 | Datos | Calcular y almacenar los importes con aritmética decimal exacta, sin errores de redondeo por punto flotante. |
| RNF-24 | Datos | Almacenar las fechas y horas en UTC y mostrarlas en hora local. |
| RNF-25 | Datos | Impedir editar o borrar los registros de la bitácora. |
| RNF-26 | Datos | Generar un respaldo antes de actualizar la estructura de datos al instalar una versión nueva. |
| RNF-27 | Datos | Explicar al Dueño, antes de la primera captura, qué datos se guardan, dónde y quién los ve, sin prometer ocultar información a las autoridades. |

## Reglas de negocio

| ID | Regla |
|---|---|
| RN-01 | Precio del renglón: el precio por unidad (kilo o pieza) es, en orden de prioridad, (1) el precio especial del cliente para ese producto, (2) el de la lista o porcentaje de su tipo de cliente, (3) el precio normal del producto. |
| RN-02 | Importe del renglón = cantidad × precio por unidad, con redondeo comercial al centavo (PA-06). |
| RN-03 | Total de la venta = suma de importes de los renglones menos el descuento. |
| RN-04 | Un descuento mayor que el límite configurado (10 % por defecto, PA-07) solo se aplica con la autorización del Dueño, y queda en la bitácora. |
| RN-05 | Una venta a crédito exige un cliente registrado. |
| RN-06 | Una venta cobrada no se borra; solo puede pasar a Cancelada con motivo y autorización del Dueño. |
| RN-07 | Los folios de venta (T-0000) y de pedido (P-0000) son consecutivos, únicos y no se reutilizan. |
| RN-08 | Un pedido pendiente es Atrasado si su fecha y hora de entrega ya pasaron, Hoy si su entrega es hoy, y Próximo si es posterior. |
| RN-09 | Una cuenta por cobrar es Vencida si pasó su fecha de vencimiento, Por vencer si faltan menos días que el umbral configurado (3 días por defecto), y Al corriente en los demás casos. El vencimiento es la fecha de la venta más el plazo del cliente. |
| RN-10 | Efectivo esperado del turno = fondo inicial + ventas en efectivo + abonos en efectivo + otros ingresos − gastos en efectivo − retiros del dueño. Diferencia de caja = efectivo contado − efectivo esperado. |
| RN-11 | Ingresos del periodo = ventas cobradas (contado, tarjeta, transferencia) + abonos de clientes. Las ventas a crédito se cuentan como ingreso cuando se abonan, no al venderse (decisión del propietario, PA-04). |
| RN-12 | La cantidad es mayor que cero; en kilos tiene hasta tres decimales y no supera el máximo configurable por renglón (100 kg por defecto, PA-06); en piezas es un número entero. |
| RN-13 | El sistema no controla inventario ni existencias; los kilos y las piezas son solo estadística de venta. |
| RN-14 | Los retiros del dueño no son gastos del negocio ni reducen la utilidad aproximada. |
| RN-15 | Utilidad aproximada = ingresos − gastos (incluidas las compras a proveedores); no sustituye a la contabilidad. |
| RN-16 | El buscador de Inicio ignora mayúsculas y acentos y acepta coincidencia parcial; "121" encuentra "T-0121". |
| RN-17 | Un Cajero solo abre y cierra su propio turno y no ve los turnos anteriores; el Dueño puede ver todos (PA-20). |
| RN-18 | Un abono se aplica primero al ticket con saldo más antiguo; lo que sobra pasa al siguiente ticket por antigüedad (PA-18). |
| RN-19 | El precio de cada renglón de un pedido se fija al capturarlo, según RN-01, y se conserva al surtir aunque después cambie el catálogo (PA-19). |
| RN-20 | Un cliente solo se da de baja si su saldo es $0.00 y no tiene pedidos pendientes; un cliente dado de baja no aparece para vender ni para pedidos, pero conserva su historial. |
| RN-21 | Cada producto pertenece a exactamente una categoría; una categoría con productos no puede eliminarse. |
| RN-22 | Solo el Dueño fija o cambia el límite de crédito, el plazo de pago y los precios especiales de un cliente; el Cajero solo los consulta. |

Las reglas provisionales P-01 a P-09 (pendientes de confirmar) están en la sección 6 de CLAUDE.md.
