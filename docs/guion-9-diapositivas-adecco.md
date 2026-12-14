# Guion de 9 diapositivas · TALLER .NET (Fundación Adecco)

Versión del guion de Google Docs «Guion presentación ASP.NET – Fundación Adecco» con los datos reales del proyecto. Duración estimada: 10 min 15 s, sin preguntas.

| # | Diapositiva | Tiempo |
|:-:|---|:-:|
| 01 | Portada | 0:30 |
| 02 | Integrantes | 0:40 |
| 03 | Resumen del proyecto | 1:15 |
| 04 | Roles del equipo | 1:00 |
| 05 | Demo en directo | 3:30 |
| 06 | Funcionalidades a futuro | 1:10 |
| 07 | Dificultades que hemos tenido | 1:15 |
| 08 | Agradecimientos | 0:35 |
| 09 | Dudas, ruegos y preguntas | 0:20 + preguntas |

---

## 01 · Portada · 30 s

**En la diapositiva:** TALLER .NET · Aplicación web con ASP.NET Core MVC · Grupo 3 · Fundación Adecco. Logotipo del taller (`wwwroot`).

**Guion:**
> «Buenos días. Somos el Grupo 3 y hoy presentamos TALLER .NET, una aplicación web para gestionar un taller mecánico que hemos desarrollado durante la formación de Fundación Adecco. Vamos a explicar qué problema aborda, cómo nos hemos organizado, qué hemos construido y qué retos hemos afrontado. Después haremos una demostración en directo.»

**Transición:** Primero, el equipo que está detrás.

---

## 02 · Integrantes · 40 s

**En la diapositiva:** nombre y responsabilidad principal de cada persona.

- Iván López
- Rafa Gamero
- Ricardo Horcajo
- Rubén García

**Guion:**
> «El equipo lo formamos Iván, Rafa, Ricardo y Rubén. Hemos repartido el desarrollo, el diseño, la base de datos, las pruebas, el despliegue y la documentación según las necesidades del proyecto. Hemos contado además con el apoyo de nuestros mentores, Alan Sastre y María del Olmo. Ahora veremos qué hemos construido.»


---

## 03 · Resumen del proyecto · 1 min 15 s

**En la diapositiva:**

| Bloque | Contenido |
|---|---|
| Problema | Talleres pequeños con partes en papel, stock que no cuadra, costes a mano y clientes sin información |
| Destinatarios | El taller (`Admin`, `Mechanic`) y sus clientes (`Customer`) |
| Propuesta de valor | Vehículos, reparaciones con estados, almacén de recambios y área privada del cliente |
| Tecnologías | .NET 10, ASP.NET Core MVC con Razor, Entity Framework Core, ASP.NET Core Identity, Bootstrap/AdminLTE, xUnit, Docker y GitHub Actions |
| Captura | Portada pública con las cifras del taller |

**Guion:**
> «Cuando una reparación cambia de estado, el mecánico y el cliente necesitan ver la misma información. TALLER .NET centraliza esa operativa: el taller registra clientes, vehículos y reparaciones con su mecánico y su estado; el almacén de recambios descuenta stock automáticamente cuando se usa una pieza; y cada cliente tiene un área privada donde ve solo sus vehículos, el estado de sus reparaciones y el coste total. Está hecha con ASP.NET Core MVC, que separa presentación, peticiones y lógica; Entity Framework Core para la persistencia; e Identity para cuentas, roles y verificación en dos pasos.»

**Base de datos:** la demo local usa SQLite. El despliegue configurado para Cloud Run usa PostgreSQL y aplica las migraciones al arrancar.

**Transición:** Ahora, cómo nos repartimos el trabajo.

---

## 04 · Roles del equipo · 1 min

**En la diapositiva:** interfaz y formularios, reglas de negocio, persistencia, pruebas y despliegue.

**Guion:** «El formulario recoge la reparación, las reglas del taller determinan quién puede modificarla y la base conserva el trabajo y las piezas. Las pruebas comprueban que esas partes funcionan juntas. Vamos a verlo con una reparación».

**Transición:** Pasamos a la aplicación funcionando.

---

## 05 · Demo en directo · 3 min 30 s

**En la diapositiva de apoyo:** «Recorrido: inicio → consulta → reparación → stock → coste».

**Guion:** «El mecánico registra una hora de trabajo para el vehículo del cliente y añade un filtro de aceite. La mano de obra cuesta 45 € y el filtro 14,50 €. El taller ve una unidad menos en el almacén, y el cliente puede consultar los 59,50 € (sin IVA) desde su cuenta».

Sigue el [recorrido de 3 minutos y 30 segundos](demo.md#recorrido-de-3-minutos-y-30-segundos) para las pantallas, los tiempos y la alternativa si falta tiempo.

**Extras si sobra tiempo (solo si funcionan en el entorno de la demo):** botón **Reponer** stock, filtro de stock bajo, descarga de la factura en PDF y confirmación al modificar una reparación cerrada.

**Plan de contingencia:** base de datos con datos de ejemplo cargados, sesión iniciada, URL local `http://localhost:5107` comprobada y capturas de respaldo. No mostrar contraseñas.

---

## 06 · Funcionalidades a futuro · 1 min 10 s

**En la diapositiva:** hoja de ruta con tres niveles.

| Plazo | Mejora |
|---|---|
| Próxima versión | Cita y presupuesto: el cliente pide cita y aprueba el presupuesto antes de empezar |
| Medio plazo | Reposición de stock con entradas de almacén y su coste (hoy existe el botón Reponer y el aviso de stock bajo) |
| Futuro | Piloto con un taller real, ensayo de restauración y licencia declarada en el repositorio |

**Guion:**
> «Esta entrega cubre la gestión de vehículos, reparaciones, recambios, el área del cliente, la seguridad con roles y 2FA, las facturas en PDF y el despliegue en la nube. Como siguientes pasos planteamos, primero, que el cliente pueda pedir cita y aprobar un presupuesto; después, completar el control del almacén con las entradas de stock y su coste; y a más largo plazo, probar la aplicación en un piloto con un taller real. Son propuestas, no funcionalidades que ya existan.»

---

## 07 · Dificultades que hemos tenido · 1 min 15 s

**En la diapositiva:** problema → decisión → solución → aprendizaje. Casos reales sacados del historial y del planning.

| Problema | Decisión y solución | Aprendizaje |
|---|---|---|
| **Integridad de datos:** al eliminar una reparación cerrada se devolvía al stock una pieza ya montada; eliminar un usuario con vehículos daba error 500 | Solo las reparaciones abiertas devuelven piezas; se avisa al eliminar usuarios con datos y se propone desactivar la cuenta | Las reglas de negocio deben validarse en el servidor y probarse con casos límite |
| **De SQLite a producción:** el esquema se recreaba en cada arranque y no había migraciones | Migraciones de EF Core solo para producción (PostgreSQL) y despliegue automático en Cloud Run desde `main` | Separar entornos de desarrollo y producción desde el principio |
| **Trabajo en equipo con Git:** conflictos entre ramas y fusiones cruzadas | Ramas por funcionalidad, pull requests y revisión antes de fusionar | Planificar y probar antes de integrar |

**Guion:**
> «Una dificultad fue la integridad de los datos: descubrimos que eliminar una reparación ya cerrada devolvía al stock piezas que ya se habían montado, y que borrar un usuario con vehículos provocaba un error. Lo corregimos en el servidor y añadimos pruebas. Otra fue pasar de una base de datos de desarrollo a producción: tuvimos que introducir migraciones y desplegar en la nube. Y, por último, la coordinación con Git nos enseñó a trabajar con ramas y pull requests y a probar antes de integrar.»

---

## 08 · Agradecimientos · 35 s

**En la diapositiva:** Fundación Adecco · profesorado y mentores (Alan Sastre, María del Olmo) · compañeros.

**Guion:**
> «Damos las gracias a nuestros mentores, Alan Sastre y María del Olmo, y a todo el profesorado por sus explicaciones, su disponibilidad y su orientación. Agradecemos a Fundación Adecco la oportunidad de aprender y desarrollar un proyecto en equipo, y a nuestros compañeros por compartir conocimientos durante todo el proceso.»

**Nota:** Confirmar el nombre completo de cada persona antes de nombrarla.

---

## 09 · Dudas, ruegos y preguntas · 20 s + preguntas

**En la diapositiva:** «¿Alguna pregunta?» · logotipo · QR al repositorio <https://github.com/certidevs/g3_aspnet> (comprueba el acceso desde una sesión sin autenticar antes de presentar).

**Guion:**
> «Hasta aquí nuestra presentación. Esperamos haberos mostrado no solo el resultado, sino también cómo hemos trabajado y lo que hemos aprendido. Muchas gracias. ¿Tenéis alguna pregunta?»

**Respuestas cortas a preguntas probables:**

| Pregunta | Respuesta |
|---|---|
| ¿Está listo para usarse en un taller? | Es un prototipo avanzado. Falta el piloto real, el ensayo de restauración y los acuerdos de datos. |
| ¿Puede un cliente modificar reparaciones? | No. Solo consulta las de sus vehículos y el servidor lo comprueba. |
| ¿Qué pasa si se cierra una reparación? | Solo un administrador puede modificarla y debe confirmarlo. |
| ¿Por qué SQLite y PostgreSQL? | SQLite para desarrollo y formación; PostgreSQL para producción en la nube. |

---

Material de ensayo: [guías por rol](guias-por-rol/README.md) y [dossier para la sesión larga](presentacion-adecco.md).

## Lista de verificación

- [ ] Comprobar que las tecnologías mencionadas coinciden con `G3AspNet.csproj` en la versión final.
- [ ] Ensayar la demo completa con datos de ejemplo y capturas de respaldo (sin abrir «Seguridad 2FA» en cuentas con sesión abierta en otra ventana).
- [ ] Acordar quién habla, quién maneja la aplicación y quién responde cada pregunta.
- [ ] Cronometrar el total (objetivo: 10 min 15 s) y revisar el enlace del repositorio.
