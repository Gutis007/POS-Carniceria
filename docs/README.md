# Documentación — POS Carnicería Princesa

| Dato | Valor |
|---|---|
| Identificador | POS-IDX |
| Versión del documento | 1.0 |
| Fecha | 2026-11-30 |
| Autor | Enrique Xavier Marin Feliciano |
| Estado | Vigente para la versión 2 del sistema (rama `2.0`) |

Índice de los productos de trabajo que piden a una entidad muy pequeña la norma mexicana **NMX-I-059/02-NYCE
(MoProSoft)** y la internacional **ISO/IEC 29110** (perfil básico, procesos de Gestión del proyecto e Implementación
del software), con el documento que cumple cada uno y su estado.

> Los nombres de los productos de trabajo se tomaron de las descripciones públicas de las normas. Antes de una
> evaluación formal, confírmalos con el texto oficial (NYCE / ISO).

## 1. Productos de trabajo

| Producto de trabajo | Documento | Id | Estado |
|---|---|---|---|
| Especificación de requisitos | `SRS_POS_Carniceria_Princesa_v1.4.docx` (versiones 1.0 y 2 del sistema, con tabla de contenido) y su resumen `requisitos.md` | POS-REQ | Hecho; **sin validar en campo** (puerta G1); prioridad de RF-69 a RF-71 por confirmar (Q-43) |
| Diseño de software | `diseno-de-software.docx`, `pantallas.md`, prototipo en Figma y diagrama de clases en Lucidchart (enlaces en `CLAUDE.md`) | POS-DIS, POS-PAN | Hecho |
| Componentes de software (código) | `src/` | — | Hecho (versión 2) |
| Casos y procedimientos de prueba | `tests/` y `plan-de-pruebas.md` secciones 7 y 8 | POS-PDP | Hecho; faltan por registrar M-01, M-02, M-04 a M-07 y M-13 |
| Registro de trazabilidad | `plan-de-pruebas.md` sección 9 | POS-PDP | Hecho |
| Reporte de pruebas | `plan-de-pruebas.md` sección 10 | POS-PDP | Hecho para las automáticas |
| Resultados de verificación (rendimiento) | `prueba-de-concepto.md` | POS-PDC | Hecho en el equipo de desarrollo; falta el equipo de la carnicería |
| Guía de operación | `guia-de-operacion.docx` | POS-GOP | Hecho; falta probarla al instalar en la carnicería |
| Manual de usuario | — | — | **Falta** |
| Documentación de mantenimiento | `CLAUDE.md` (comandos, convenciones y reglas), `diseno-de-software.docx` y `decisiones.md` | — | Hecho, repartido en esos tres documentos |
| Registro de decisiones y solicitudes de cambio | `decisiones.md` | POS-DEC | Hecho |
| Dudas abiertas | `pendientes.md` | POS-PEN | 8 abiertas (Q-34, Q-39, Q-40, Q-41, Q-42, Q-43, Q-44 y Q-45) |
| Configuración del software (control de versiones) | Git: rama `master` (versión 1) y `2.0` (versión 2); bloque de control en cada documento | — | Hecho desde el 2026-11-26 |
| Plan del proyecto | `CLAUDE.md` sección 13 (orden de construcción) | — | **Parcial**: no tiene calendario, recursos ni riesgos del proyecto |
| Registro de aceptación del cliente | — | — | **Pendiente** (puerta G1: entrevista y validación con el carnicero) |

## 2. Control de los documentos

- Cada documento empieza con su bloque de control: identificador, versión, fecha, autor y estado. Los documentos en Word
  (SRS, diseño y guía de operación) llevan además una tabla de contenido; al editarlos, actualízala en Word
  (clic derecho → Actualizar campos).
- Al cambiar un documento se sube su versión y se agrega una fila a su historial, o una entrada nueva en los registros
  (`decisiones.md`, `pendientes.md`).
- Los cambios se guardan en Git con mensajes en español (CLAUDE.md sección 12). Antes del 2026-11-26 el proyecto no
  estaba en Git.
- Si dos documentos se contradicen, manda el orden de "Fuentes de verdad" de `CLAUDE.md`.
