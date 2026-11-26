# Preguntas pendientes para el usuario

Dudas que surgieron mientras el usuario no estaba. Ninguna se resolvió por suposición: el código
deja marcado el punto con `// PENDIENTE (Q-xx)` o usa el comportamiento más conservador que no
inventa reglas. Al responder, anotar la decisión en `decisiones.md` y borrar la pregunta de aquí.

| ID | Fecha | Pregunta | Dónde afecta | Qué se hizo mientras tanto |
|---|---|---|---|---|
| Q-34 | 2026-11-22 | Para la impresora térmica (D-71, D-84, D-90): ¿se conoce la marca o el modelo? Falta probar con la impresora real la tabla de caracteres PC850, el corte de papel y el pulso del cajón. | Impresión (paso 12) | La impresión y el cajón están hechos con comandos ESC/POS comunes; no se han probado con la impresora real. |
| Q-39 | 2026-11-23 | ¿Qué tamaño de pantalla debe traer la App de inicio (D-96)? Pediste "reducir un poco"; se puso 90 %. Se puede elegir de 80 % a 100 % en Ajustes. | `EscalaInterfaz.Predeterminada` y la migración `EscalaInterfazD96` | Arranca en 90 %; el Dueño lo cambia en Ajustes. |
| Q-40 | 2026-11-23 | Lector de código de barras (D-100; en la versión 2 trabaja en Ventas, Pedidos y Catálogo, D-110): todavía no se tiene. ¿Qué marca o modelo será? Hay que probar que sea USB en modo teclado y que termine con Enter, y que escriba lo bastante rápido (menos de 35 ms entre caracteres). | `DetectorEscaner` (Ventas y Catálogo) | Hecho para un lector USB común en modo teclado; no se ha probado con uno real. Con el cursor en un cuadro de texto también se puede escribir el código y presionar Enter. |
| Q-41 | 2026-11-26 | Báscula (D-111): ¿qué marca y modelo es? Hace falta su manual para saber la velocidad, el comando para pedir el peso y el formato de lo que manda, y probarla conectada. | `InterpreteBascula`, `FuentePesoSerial` y Ajustes → Báscula | Hecho para el formato más común (un renglón con el peso y "kg" o "g"); no se ha probado con la báscula real. Sin báscula, los kilos se escriben. |
