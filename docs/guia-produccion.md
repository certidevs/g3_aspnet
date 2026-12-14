# Guía de funcionamiento en producción

Esta guía explica en lenguaje claro y **sin tecnicismos** cómo funciona **TALLER .NET** cuando está publicada en internet (en la nube de Google, dentro del centro de datos de **Madrid**), cómo se actualiza y cómo se protegen los datos del taller.

Documentos relacionados: [Despliegue técnico](despliegue.md) · [Configuración](configuracion.md) · [Demostración](demo.md).

![Arquitectura de TALLER .NET en producción: el navegador entra por HTTPS a Cloud Run, que usa Cloud SQL PostgreSQL, Cloud Storage y Secret Manager; GitHub publica las versiones con Cloud Build y Artifact Registry. Todo está en la región de Madrid de Google Cloud](img/arquitectura-gcp-taller.jpg)

---

## 1. Qué hace cada pieza del esquema

Imagina la aplicación publicada en internet como un taller donde cada servicio de Google se encarga de una única función:

| Pieza del diagrama | Qué es en palabras sencillas | Por qué la usamos |
|---|---|---|
| **Usuarios del Taller (Navegador)** | El móvil u ordenador desde el que entran el jefe de taller, los mecánicos o los clientes. | No hace falta instalar ningún programa: todo funciona entrando a una dirección web segura (con el candado en la barra del navegador). |
| **Cloud Run (Servidor Web Automático)** | El motor que atiende las visitas y muestra las pantallas de la aplicación. | **Ahorra dinero:** cuando alguien entra a la web se enciende al instante, si entran muchas personas a la vez abre copias de apoyo, y cuando nadie la usa pasa a reposo para no gastar. |
| **Cloud SQL PostgreSQL (Base de datos)** | El archivador principal donde se guardan cuentas, coches, reparaciones, piezas y facturas. | Aunque el servidor web se apague por la noche cuando no hay visitas, **los datos nunca se borran**: quedan guardados de forma permanente aquí. |
| **Cloud Storage (Avatares)** | Una carpeta permanente en la nube conectada al servidor web. | Guarda las fotos de perfil fuera del servidor temporal para que no se pierdan al reiniciar. Las fotos de los vehículos se guardan en la base de datos por el mismo motivo. |
| **Secret Manager (Caja fuerte)** | El lugar donde se guardan bajo llave las contraseñas de conexión a la base de datos y de administración. | Evita escribir contraseñas dentro de los archivos del proyecto, de modo que nadie que vea el código en GitHub pueda leerlas. |
| **GitHub → Cloud Build → Artifact Registry** | La cadena de montaje automática cuando el equipo termina una mejora. | Toma el código nuevo de GitHub, comprueba que las pruebas pasen, empaqueta una versión cerrada lista para funcionar (*Cloud Build*), guarda una copia numerada en el almacén (*Artifact Registry*) y la publica sin cortar el servicio. |

---

## 2. Diferencia entre trabajar en nuestro ordenador y en internet

La aplicación es la misma en ambos sitios; lo único que cambia son **los ajustes con los que arranca**:

- **En nuestro ordenador (modo de pruebas):**
  - Usa un archivo pequeño en nuestra carpeta local en vez de conectarse a internet, para poder trabajar rápido y sin depender de terceros.
  - Cada vez que arrancamos el programa, limpia ese archivo y vuelve a cargar los coches y reparaciones de ejemplo para poder ensayar siempre desde cero.
- **En internet (modo de producción en Google Cloud):**
  - **Nunca borra los datos al arrancar:** conserva todo lo que hayan registrado el taller y sus clientes.
  - Si añadimos un campo nuevo en una actualización (por ejemplo, la fecha de entrega del vehículo), la aplicación actualiza las tablas por sí sola al encenderse sin perder lo que ya estaba guardado.
  - Carga los datos reales del taller (nombre fiscal, dirección, teléfono, horario e IVA para las facturas en PDF) desde la configuración de producción.

> [!IMPORTANT]
> **¿Cómo cambiamos un ajuste sin tocar el código?**
> Desde el panel de Google Cloud podemos cambiar opciones individuales (como activar o desactivar datos de demostración, cambiar el teléfono del taller o actualizar una contraseña en la caja fuerte) sin tener que reprogramar la aplicación.

---

## 3. Cómo protegemos la seguridad y evitamos fallos

1. **Conexiones cifradas:** tanto el acceso desde el navegador como la comunicación entre el servidor web y la base de datos viajan cifrados.
2. **Permisos mínimos:** cada pieza solo tiene permiso para hacer su trabajo concreto (el servidor web solo puede leer su propia caja fuerte y su propia carpeta de fotos).
3. **Comprobación del estado:** la aplicación ofrece dos direcciones que indican si la web responde y si puede hablar con la base de datos. Sirven para vigilarla con alertas (consulta [Observabilidad](observabilidad.md)).
4. **Vuelta atrás inmediata si algo sale mal:** como el almacén de versiones (*Artifact Registry*) conserva las últimas versiones publicadas, si una actualización nueva tuviera algún problema podemos volver a la versión anterior en segundos.
5. **Sesiones estables:** la información que mantiene las sesiones abiertas se guarda también en la base de datos, de modo que aunque el servidor entre en reposo y vuelva a encenderse, el usuario no tiene que volver a escribir su contraseña cada pocos minutos.

---

## 4. Control del gasto

El montaje está pensado para que mantener la aplicación disponible cueste lo mínimo posible:

- El **servidor web** pasa a reposo cuando nadie visita la página (coste cero mientras nadie entra) y tiene un tope máximo de copias simultáneas para evitar sorpresas.
- El **almacén de versiones** limpia automáticamente las copias antiguas y conserva solo las 5 más recientes.
- La **base de datos** usa el tamaño más reducido disponible y se puede **pausar con una orden** los días o semanas en que no haya demostraciones previstas, reactivándola antes de enseñar el proyecto.

---

## 5. Respuestas sencillas para preguntas habituales en la presentación

- **«¿Dónde está alojada la aplicación y dónde están los datos?»**
  En la nube de Google, en la región de **Madrid**. Los datos se guardan en la Unión Europea.
- **«Si subís un cambio nuevo a GitHub, ¿cómo llega a la web pública?»**
  Primero se pasan automáticamente todas las pruebas de calidad; solo si todo funciona bien, el sistema empaqueta la nueva versión y reemplaza la anterior sin dejar la web caída.
- **«¿Qué ocurre si se apaga el servidor cuando no entra nadie?»**
  Nada se pierde: los datos viven separados en la base de datos y las imágenes en el almacén de archivos. En cuanto entra la siguiente visita, el servidor arranca de nuevo y todo sigue donde estaba.
- **«¿Dónde están guardadas las contraseñas del sistema?»**
  En ningún archivo del código fuente. Están guardadas en la caja fuerte de Google (*Secret Manager*) y el servidor las lee directamente en el momento de encenderse.
