# Informe EC4 - ApiCatalogo_Galactico

Estudiante: Adrian Mateo Montaño Cespedes
Proyecto: ApiCatalogo_Galactico (.NET 10, Entity Framework Core, MySQL 8.4)

## 1. Seguridad

cuando estaba revisando el proyecto antes de esta entrega, encontré tres riesgos reales que dejaban expuesta la API:

1. Endpoints de escritura abiertos sin autenticación. Cualquier persona podía hacer peticiones POST, PUT o DELETE sobre las tablas del catálogo sin tener sesión iniciada ni permisos, pudiendo modificar o borrar registros directamente.
2. Ausencia de control de dueño en los recursos. Las naves no estaban asociadas a ningún usuario, así que no había forma de saber quién creó cada registro ni de impedir que un usuario editara o consultara la nave de otra persona.
3. Manejo inseguro de secretos y datos sensibles. La cadena de conexión y las configuraciones críticas dependían de archivos que podían terminar subidos al repositorio, y faltaba asegurarse de que las contraseñas se guarden con hash y que los DTOs de salida no expongan datos internos como el hash de la contraseña.

Para corregir esto hice los siguientes cambios en el proyecto:

Primero saqué todos los secretos del código y de `appsettings.json`. En local la conexión a MySQL, las claves de JWT y cifrado, y las credenciales del primer administrador se cargan con `dotnet user-secrets`. En Docker entran por medio del archivo `.env` (que quedó bloqueado en `.gitignore`) y en Render se cargan desde las variables de entorno del panel. Además, las contraseñas ahora pasan por `IPasswordHasher<Usuario>` antes de guardarse en MySQL y los DTOs que devuelve la API nunca incluyen `PasswordHash`.

Segundo, elegí `Nave` como recurso con dueño y le agregué la relación con `Usuario` (`UsuarioId`) junto con su migración en Entity Framework. Cuando alguien consulta por ID o intenta modificar una nave, el controlador compara el claim `sub` del token con el `UsuarioId` del registro. Si no coinciden y el usuario tampoco tiene rol `Administrador`, la API corta la operación, responde con `403 Forbidden` y deja un aviso en el log.

## 2. Autenticación y autorización

Implementé el endpoint `POST /api/auth/login` verificando la contraseña contra el hash guardado en la base de datos. Si las credenciales son válidas, se genera un token JWT firmado con HMAC-SHA256 usando una clave de 32 bytes en Base64. El token guarda el id del usuario (`sub`), el correo (`email`), el nombre (`name`) y el rol (`role`).

Todas las rutas de escritura quedaron protegidas con `[Authorize]`, y las operaciones de administración de usuarios como `GET /api/usuarios` y `POST /api/usuarios` quedaron restringidas únicamente al rol `Administrador`. También agregué un rate limiter en el login para permitir como máximo 5 intentos por minuto por dirección IP; al sexto intento fallido la API responde `429 Too Many Requests`.

La política de CORS no quedó fija en código, sino leída desde configuración según el entorno: en local toma el origen desde `appsettings.json` (`http://localhost:5173`), en Docker entra desde `.env` en el `docker-compose.yml`.

Probé las rutas sin token, con un usuario de rol `Editor` y con el `Administrador`, obteniendo estas respuestas:

| Ruta | Sin token | Token de Editor | Token de Administrador |
| :--- | :--- | :--- | :--- |
| GET /health | 200 OK | 200 OK | 200 OK |
| GET /api/auth/yo | 401 Unauthorized | 200 OK | 200 OK |
| GET /api/usuarios | 401 Unauthorized | 403 Forbidden | 200 OK |
| POST /api/usuarios | 401 Unauthorized | 403 Forbidden | 201 Created |
| GET /api/naves/{id} (propia) | 401 Unauthorized | 200 OK | 200 OK |
| PUT /api/naves/{id} (propia) | 401 Unauthorized | 204 No Content | 204 No Content |
| PUT /api/naves/{id} (de otro usuario) | 401 Unauthorized | 403 Forbidden | 204 No Content |

## 3. Logs y manejo de errores

Configuré Serilog en `Program.cs` y `appsettings.json` para que escriba los eventos en consola y en archivos dentro de `logs/` con rotación diaria (`rollingInterval: Day`). La carpeta `logs/` quedó agregada al `.gitignore` para no subir archivos de registro al repositorio.

Agregué `ContextoPeticionMiddleware` para interceptar cada petición, asignarle un identificador de correlación corto (`cid`) que también viaja de vuelta en la cabecera `X-Correlation-Id`, calcular la huella del cliente con un hash SHA-256 recortado a partir de la IP y el `User-Agent`, y medir cuánto tarda la API en responder usando `Stopwatch`.

Para los errores inesperados agregué como vi en el ejemplo `ManejadorGlobalExcepciones` implementando `IExceptionHandler`. Cuando salta una excepción no controlada, el error completo con su pila de llamadas se guarda solamente en el log; hacia el cliente se devuelve un `ProblemDetails` limpio con el código HTTP (`409` para conflictos de clave duplicada o relaciones en MySQL, y `500` para errores internos) junto con el `correlationId` para poder ubicar el fallo después. Por último, cada vez que una petición termina en `403 Forbidden`, se registra una línea con nivel `Warning` indicando el recurso al que se intentó acceder.

Este es un fragmento real tomado de mi archivo de log durante una prueba:

```text
2026-11-30 21:06:34.904 INF cid=df966651 ip=::1 ua=[Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36 Edg/158.0.0.0] huella=c302f75c4176 GET /openapi/v1.json respondió 200 en 500 ms (usuario anonimo)
2026-11-30 21:07:42.452 INF cid=0f057580 ip=::1 ua=[Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36 Edg/158.0.0.0] huella=c302f75c4176 Login correcto para el usuario 1
2026-11-30 21:07:42.541 INF cid=0f057580 ip=::1 ua=[Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36 Edg/158.0.0.0] huella=c302f75c4176 POST /api/Auth/login respondió 200 en 711 ms (usuario anonimo)
2026-11-30 21:09:21.920 INF cid=0e69fdfb ip=::1 ua=[Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36 Edg/158.0.0.0] huella=c302f75c4176 GET /api/Auth/yo respondió 401 en 11 ms (usuario anonimo)
2026-11-30 21:09:36.428 INF cid=3226623f ip=::1 ua=[Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36 Edg/158.0.0.0] huella=c302f75c4176 GET /health respondió 200 en 11 ms (usuario anonimo)
```

Lo que muestra cada parte de esa línea es lo siguiente:

- La fecha y hora al inicio (`yyyy-MM-dd HH:mm:ss.fff`) indica el momento exacto en que se registró el evento.
- El código de tres letras (`INF`, `WRN` o `ERR`) es el nivel del log; `INF` marca peticiones normales, `WRN` se usa para accesos denegados 403 o logins incorrectos, y `ERR` para excepciones internas.
- `cid` es el identificador de correlación de 8 caracteres que coincide con la cabecera `X-Correlation-Id` de la respuesta y permite seguir una misma petición en varias líneas del archivo.
- `ip` muestra la dirección desde la que llegó la solicitud.
- `ua` guarda el `User-Agent` del navegador o herramienta con la que se hizo la llamada.
- `huella` es el resumen SHA-256 de 12 caracteres generado combinando la IP y el `User-Agent` para identificar peticiones repetidas del mismo cliente.
- Al final aparece el mensaje de la operación con el método HTTP, la ruta solicitada, el código de estado devuelto, el tiempo de respuesta en milisegundos y el identificador del usuario autenticado (o `anonimo` si no había token).

## 4. Docker y Render

Armé el `Dockerfile` en dos etapas: la primera usa `mcr.microsoft.com/dotnet/sdk:10.0` para restaurar paquetes (copiando primero solo el `.csproj` para aprovechar la caché de capas) y compilar el proyecto en modo Release; la segunda parte de `mcr.microsoft.com/dotnet/aspnet:10.0` para ejecutar solo los archivos publicados, creando la carpeta `/app/logs` con permisos para el usuario no administrador `$APP_UID`, exponiendo el puerto `8080` e incluyendo un `HEALTHCHECK` que consulta `/health`.

En `.dockerignore` excluí `bin/`, `obj/`, `logs/`, `.git/` y `.env` para que la imagen quede liviana y no lleve secretos adentro. Con `docker-compose.yml` levanté juntos el contenedor de MySQL 8.4 (expuesto en el puerto `3307` para no chocar con mi MySQL local) y el de la API, usando `depends_on` con `condition: service_healthy` para que la API espere a que la base responda antes de aplicar migraciones. Todos los secretos entran desde `.env` y dejé `.env.example` como plantilla sin valores reales.

La imagen se construyó para `linux/amd64`, se publicó de forma pública en Docker Hub y se desplegó en Render con sus variables de entorno y la ruta de salud `/health` respondiendo `200 OK` (`Healthy`).

- Imagen pública en Docker Hub: `adrianmont/catalogo-galactico-api:1.0`
- URL del servicio en Render: `https://catalogo-galactico-api.onrender.com`
- Endpoint de salud: `https://catalogo-galactico-api.onrender.com/health`

No quedó ninguna parte pendiente; tanto la ejecución local como Docker Compose y el despliegue en Render quedaron funcionando y probados.