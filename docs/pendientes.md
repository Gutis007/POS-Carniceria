# Preguntas pendientes para el usuario

| Dato | Valor |
|---|---|
| Identificador | POS-PEN |
| Versión del documento | Se actualiza con cada pregunta (abiertas: Q-34, Q-39, Q-40, Q-41, Q-42, Q-43, Q-44 y Q-45) |
| Fecha | 2026-11-30 |
| Autor | Enrique Xavier Marin Feliciano |
| Estado | Vigente |
| Producto de trabajo | Registro de dudas abiertas sobre requisitos (MoProSoft / ISO/IEC 29110; índice en `README.md`) |

Antes del 2026-11-26 el proyecto no estaba en Git; desde esa fecha el historial detallado de cada cambio está en Git (`git log -- <archivo>`).

Dudas que surgieron mientras el usuario no estaba. Ninguna se resolvió por suposición: el código
deja marcado el punto con `// PENDIENTE (Q-xx)` o usa el comportamiento más conservador que no
inventa reglas. Al responder, anotar la decisión en `decisiones.md` y borrar la pregunta de aquí.

| ID | Fecha | Pregunta | Dónde afecta | Qué se hizo mientras tanto |
|---|---|---|---|---|
| Q-34 | 2026-11-22 | Para la impresora térmica (D-71, D-84, D-90): ¿se conoce la marca o el modelo? Falta probar con la impresora real la tabla de caracteres PC850, el corte de papel y el pulso del cajón. | Impresión (paso 12) | La impresión y el cajón están hechos con comandos ESC/POS comunes; no se han probado con la impresora real. |
| Q-39 | 2026-11-23 | ¿Qué tamaño de pantalla debe traer la App de inicio (D-96)? Pediste "reducir un poco"; se puso 90 %. Se puede elegir de 70 % a 200 % en Ajustes, solo los tamaños que caben en el monitor (D-108). | `EscalaInterfaz.Predeterminada` y la migración `EscalaInterfazD96` | Arranca en 90 %; el Dueño lo cambia en Ajustes. |
| Q-40 | 2026-11-23 | Lector de código de barras (D-100; en la versión 2 trabaja en Ventas, Pedidos y Catálogo, D-110): todavía no se tiene. ¿Qué marca o modelo será? Hay que probar que sea USB en modo teclado y que termine con Enter, y que escriba lo bastante rápido (menos de 35 ms entre caracteres). | `DetectorEscaner` (Ventas y Catálogo) | Hecho para un lector USB común en modo teclado; no se ha probado con uno real. Con el cursor en un cuadro de texto también se puede escribir el código y presionar Enter. |
| Q-41 | 2026-11-26 | Báscula (D-111): ¿qué marca y modelo es? Hace falta su manual para saber la velocidad, el comando para pedir el peso y el formato de lo que manda, y probarla conectada. | `InterpreteBascula`, `FuentePesoSerial` y Ajustes → Báscula | Hecho para el formato más común (un renglón con el peso y "kg" o "g"); no se ha probado con la báscula real. Sin báscula, los kilos se escriben. |
| Q-42 | 2026-11-30 | Si el Dueño olvida su PIN, ¿cómo se recupera el acceso? Hoy la App no tiene forma de hacerlo y nadie más puede restablecerlo (P-06 pide el PIN del Dueño). | Inicio de sesión; `docs/guia-de-operacion.docx` sección 8 | Nada: la guía de operación lo marca como pendiente. No se inventó un procedimiento. |
| Q-43 | 2026-11-30 | ¿Qué prioridad tienen los requisitos nuevos de la versión 2: RF-69 (código de barras en cualquier producto), RF-70 (captura con código, Buscar producto y ventana de cantidad) y RF-71 (báscula por puerto serie)? Debe, Debería o Podría. | SRS v1.4 (sección 3.1 y matriz) y `requisitos.md` | Quedaron como "Por confirmar". Los tres ya están hechos y probados en la versión 2. |
| Q-44 | 2026-11-30 | El SRS (RF-09) dice que la pestaña ★ Favoritos muestra **los más vendidos en orden descendente**, pero la App muestra **los productos que el Dueño marca como favoritos**. ¿Cuál es la regla? | RF-09; `BuscarProductoDialogViewModel` y `CatalogoService` | No se cambió ni el SRS ni la App: el SRS v1.4 conserva el texto de RF-09 sobre los más vendidos y la App sigue igual. |
| Q-45 | 2026-11-30 | En el acomodo del ticket (D-115), ¿está bien que el folio, los productos con su importe y el TOTAL **siempre** se impriman? ¿Falta algún dato que quieras poder quitar o agregar (por ejemplo el teléfono del cliente o el número de renglones)? | Ajustes → Acomodo del ticket; P-11 | Se dejaron fijos (P-11, `PENDIENTE-CONFIRMAR`) y se ocultan solo fecha y hora, quién atendió, cliente, precio por unidad, forma de pago y cambio |
