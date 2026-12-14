# Esquema de diapositivas y notas del orador

Estructura alineada con [diapositivas-presentacion-adecco.marp.md](diapositivas-presentacion-adecco.marp.md) y el [guion de 45 minutos](guion-presentacion-adecco.md). **Puntos** = lo que ve la sala; **Notas** = lo que dices.

---

## Diapositiva 1 — TALLER .NET

**Tiempo:** 1 min

**Puntos:**

- Gestión de taller mecánico en la web
- Clientes, reparaciones y almacén
- Proyecto formativo Grupo 3 — .NET

**Notas:** Saludo. Nombres del equipo. Objetivo de la sesión: conocer el producto y las competencias, no solo la pantalla.

---

## Diapositiva 2 — El reto en el taller

**Tiempo:** 2 min

**Puntos:**

- Información repartida entre recepción, mecánico y almacén
- Poca visibilidad para el cliente
- Errores de stock y falta de trazabilidad

**Notas:** Ejemplo cotidiano: llamada del cliente pidiendo estado. Conectar con digitalización pyme sin mencionar marcas comerciales.

---

## Diapositiva 3 — Nuestra respuesta

**Tiempo:** 2 min

**Puntos:**

- Un solo sistema web
- Roles: administrador, mecánico, cliente
- Reparaciones con coste y piezas trazables

**Notas:** Enlace mental al dossier. No prometer ERP completo.

---

## Diapositiva 4 — Quién está detrás

**Tiempo:** 2 min

**Puntos:**

- Grupo 3 — equipo de desarrollo
- Formación práctica en producto real
- Repositorio abierto en GitHub

**Notas:** Mencionar mentores del README si aplica. Refuerzo empleabilidad: proyecto demostrable en entrevista.

---

## Diapositiva 5 — Competencias que trabajamos

**Tiempo:** 1 min

**Puntos:**

- .NET 10 y ASP.NET Core MVC
- Datos con Entity Framework Core
- Identity, pruebas, Docker y CI

**Notas:** Tabla ampliada en [presentacion-adecco.md](presentacion-adecco.md#competencias-y-empleabilidad).

---

## Diapositiva 6 — Arquitectura en una vista

**Tiempo:** 2 min

**Puntos:**

- Interfaz web (Bootstrap + Razor)
- Lógica de negocio en el servidor
- Base de datos relacional (SQLite en local, PostgreSQL en la nube)

**Notas:** Sin diagrama de carpetas. Tres cajas bastan.

---

## Diapositiva 7 — Actores del sistema

**Tiempo:** 2 min

**Puntos:**

- Admin — usuarios y operación completa
- Mechanic — taller día a día
- Customer — solo sus datos
- User — registro hasta asignación de rol

**Notas:** Anticipar demo cambiando rol de `User` a `Customer`.

---

## Diapositiva 8 — Modelo de datos (simplificado)

**Tiempo:** 2 min

**Puntos:**

- Usuario → vehículos → reparaciones
- Reparaciones consumen recambios (stock)
- Imagen o diagrama ER

**Notas:** Usar `docs/img/modelo_entidad_relacion.png` si el proyector falla con Mermaid.

---

## Diapositiva 9 — Demo: empezamos

**Tiempo:** 1 min (transición)

**Puntos:**

- Sesión en vivo en localhost
- Cuentas de desarrollo (no producción)
- Unos 20 minutos de recorrido

**Notas:** Cambiar al navegador. Tema claro.

---

## Diapositiva 10 — Demo: el cliente informado

**Tiempo:** (en vivo, parte B)

**Puntos:**

- Solo sus vehículos
- Detalle con coste y piezas
- Confianza y transparencia

**Notas:** Mientras se navega, narrar beneficios; no leer la slide.

---

## Diapositiva 11 — Demo: el mecánico y el almacén

**Tiempo:** (en vivo, parte C)

**Puntos:**

- Reparación nueva
- Pieza consumida → stock actualizado
- Aviso si no hay stock

**Notas:** Es el momento más visual y técnico de la sesión.

---

## Diapositiva 12 — Demo: precio histórico

**Tiempo:** (en vivo, parte D)

**Puntos:**

- El catálogo puede subir de precio
- Las reparaciones pasadas conservan el importe de entonces

**Notas:** Importante para talleres y facturación coherente.

---

## Diapositiva 13 — (Pausa / preguntas breves)

**Tiempo:** 0–2 min

**Puntos:**

- ¿Alguna duda del recorrido?

**Notas:** Si van retrasados, omitir y seguir.

---

## Diapositiva 14 — Integridad de los datos

**Tiempo:** 2 min

**Puntos:**

- No se borra un vehículo con historial
- No se borra un recambio ya usado
- Historial protegido

**Notas:** Demo rápida demo.md §4 si hay tiempo.

---

## Diapositiva 15 — Cómo se calcula el coste

**Tiempo:** 1 min

**Puntos:**

- Horas × tarifa + piezas
- Se calcula al consultar, no «a ojo»

**Notas:** Opcional: fórmula en guía funcional.

---

## Diapositiva 16 — Stock automático

**Tiempo:** 1 min

**Puntos:**

- Alta, edición y baja de piezas mueven el almacén
- Cantidades con límites razonables

**Notas:** Refuerza el pilar «almacén conectado».

---

## Diapositiva 17 — Calidad y método

**Tiempo:** 1 min

**Puntos:**

- Tests automatizados
- Integración continua en GitHub
- Pull requests y documentación

**Notas:** Insignia de CI del README.

---

## Diapositiva 18 — Madurez hoy

**Tiempo:** 2 min

**Puntos:**

- Prototipo funcional avanzado
- Entorno de formación y demo
- SQLite local y migraciones PostgreSQL al arrancar

**Notas:** Tono neutral: siguiente paso claro, no excusa.

---

## Diapositiva 19 — Hoja de ruta hacia un piloto

**Tiempo:** 2 min

**Puntos:**

- Ensayar la restauración de una copia de seguridad
- Cita previa y presupuesto del cliente
- Reposición de stock con historial de entradas
- Licencia y acuerdos con la empresa colaboradora
- Piloto controlado con un taller real

**Notas:** Los mismos cinco hitos del dossier. Si falta tiempo, quédate con los tres primeros.

---

## Diapositiva 20 — Colaboración con empresas

**Tiempo:** 1 min

**Puntos:**

- Usuarios de prueba (recepción, mecánico, cliente)
- Comentarios en 4–6 semanas, sin integrar su ERP
- RGPD y hosting en fase piloto

**Notas:** Puerta abierta a Fundación Adecco como facilitador.

---

## Diapositiva 21 — Resumen

**Tiempo:** 1 min

**Puntos:**

- Digitalización concreta del taller
- Equipo con tecnologías actuales del mercado
- Listos para siguiente fase con socio

**Notas:** Una frase memorable por persona del equipo (opcional).

---

## Diapositiva 22 — Gracias / contacto

**Tiempo:** 1 min

**Puntos:**

- Repositorio: certidevs/g3_aspnet
- Documentación y demo en la wiki
- Preguntas

**Notas:** QR o URL corta si lo tenéis preparado.
