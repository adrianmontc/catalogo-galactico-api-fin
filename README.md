# ApiCatalogo_Galactico

API REST de catálogo galáctico desarrollada con **ASP.NET Core 10**, **Entity Framework Core + MySQL 8.4**, **JWT**, **Serilog** y **Docker**.

Hay dos formas de correrla:

- **Opción A – Local:** MySQL instalado en tu máquina + `dotnet run`. Ideal para programar, depurar y usar Swagger.
- **Opción B – Docker:** API y MySQL en contenedores con `docker compose`. Así se empaqueta y despliega.

---

## Qué incluye el proyecto

El sistema administra cinco entidades principales con arquitectura en capas (`Controllers`, `Services`, `Data`, `Models`, `Dtos`, `Middleware`):

- **Personajes:** registro con especie, facción (`Rebelde`, `Imperio`, `Neutral`), afiliación, sensibilidad a la Fuerza y estado (`vivo`, `muerto`, `desconocido`).
- **Cards:** estadísticas de combate en relación `1:1` con cada personaje (poder, habilidad especial, arma y nivel de peligrosidad).
- **Eventos:** registro histórico de batallas (escala BBY/ABY), participantes, bajas confirmadas, cálculo de MVP y simulación de enfrentamientos.
- **Naves:** relación `1:N` con `Personajes` y control de propiedad mediante `UsuarioId` (solo el dueño de la nave o un `Administrador` puede consultarla o modificarla). Además protege datos sensibles:
  - `CodigoIgnicionHash`: guardado únicamente como hash irreversible con `PasswordHasher<Nave>`.
  - `CoordenadasHangar`: guardado cifrado en MySQL con `AesGcm` y devuelto descifrado por la API.
- **Usuarios y autenticación:** login con verificación de hash, emisión de JWT con rol (`Administrador` o `Editor`), límite de intentos en login (5 por minuto por IP), CORS por configuración, logs con Serilog (consola + archivo con rotación diaria), `X-Correlation-Id` con huella de cliente y manejador global de errores con `ProblemDetails`.

También cuenta con tres endpoints analíticos que cruzan datos de las tablas:

- `GET /api/eventos/{id}/despliegue-flota`
- `GET /api/personajes/{id}/expediente-piloto`
- `GET /api/eventos/{id}/refuerzos-disponibles?poderMinimo=120`

---

## Opción A – Correr en local

### Requisitos

- [.NET 10 SDK](https://dotnet.microsoft.com/)
- MySQL Server 8.4 (o 8.0+) corriendo en el puerto `3306`

### 1. Crear la base de datos y el usuario en MySQL

Con el usuario `root`:

```sql
CREATE DATABASE catalogo_galactico_db CHARACTER SET utf8mb4;

CREATE USER 'galactico_user'@'localhost' IDENTIFIED BY 'ElijanUnaClaveSegura';

GRANT ALL PRIVILEGES ON catalogo_galactico_db.* TO 'galactico_user'@'localhost';
FLUSH PRIVILEGES;
```

Comprueba que puedes entrar con el usuario nuevo y que la base arranca vacía:

```bash
mysql -u galactico_user -p catalogo_galactico_db
```

```sql
SHOW TABLES;
```

### 2. Clonar y restaurar paquetes

```bash
git clone [https://github.com/adrianmontc/catalogo-galactico-api-fin.git](https://github.com/adrianmontc/catalogo-galactico-api-fin.git)
cd ApiCatalogo_Galactico
dotnet restore
```

Si algún paquete no se restaura bien, puedes reinstalarlos con:

```bash
dotnet add package Pomelo.EntityFrameworkCore.MySql --version 9.0.0
dotnet add package Microsoft.EntityFrameworkCore.Design --version 9.0.0
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer --version 10.0.0
dotnet add package Serilog.AspNetCore --version 10.0.0
dotnet build
```

### 3. Guardar los secretos con Secret Manager

Los secretos **nunca** van en `appsettings.json` (ese archivo sí se sube a Git).

```bash
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=catalogo_galactico_db;User=galactico_user;Password=SU_CLAVE"
```

Genera **dos claves distintas** de 32 bytes (256 bits) en Base64: una para cifrado AES y otra para firmar los JWT.

**Windows (PowerShell):**

```powershell
$bytes = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
[Convert]::ToBase64String($bytes)
```

**macOS y Linux:**

```bash
openssl rand -base64 32
```

Guarda ambas claves junto con las credenciales del primer administrador:

```bash
dotnet user-secrets set "Cifrado:Clave" "PEGA_AQUI_LA_PRIMERA_CLAVE"
dotnet user-secrets set "Jwt:Clave" "PEGA_AQUI_LA_SEGUNDA_CLAVE"
dotnet user-secrets set "Admin:Email" "admin@galactico.local"
dotnet user-secrets set "Admin:Password" "UnaClaveDe8OMas"
dotnet user-secrets list
```

> Ambas claves deben estar en Base64 y tener 32 bytes (256 bits). Si falta alguna o tiene otro tamaño, la API se detiene al arrancar e indica el motivo.

### 4. Verificar la versión de MySQL

En `appsettings.json` revisa que coincida con tu servidor local (`SELECT VERSION();`):

```json
"MySql": { "Version": "8.4.0" }
```

### 5. Correr la API

```bash
dotnet run
```

Al iniciar, la API hace dos cosas automáticamente:

1. **Aplica las migraciones pendientes** y crea todas las tablas en MySQL (no hace falta correr `dotnet ef database update` manualmente).
2. **Crea el primer usuario `Administrador`** usando `Admin:Email` y `Admin:Password` solo si la tabla `Usuarios` está vacía.

Abre Swagger (disponible solo en entorno `Development`) en la dirección que muestre la consola, por ejemplo `http://localhost:5109/swagger`, y verifica la salud en `http://localhost:5109/health`.

### Migraciones con EF (solo si modificas los modelos)

```bash
dotnet tool install --global dotnet-ef --version 9.0.0
dotnet ef --version

dotnet ef migrations add NombreDelCambio
dotnet ef database update
```

Si `database update` falla por la conexión, pásale la cadena directamente:

```bash
dotnet ef database update --connection "Server=127.0.0.1;Port=3306;Database=catalogo_galactico_db;Uid=galactico_user;Password=SU_CLAVE;SslMode=none"
```

Para comprobar los datos protegidos directamente en MySQL:

```sql
SHOW TABLES;
DESCRIBE Naves;
SELECT Id, Nombre, Modelo, CodigoIgnicionHash, CoordenadasHangar FROM Naves;
```

Si la cadena de conexión da problemas, vuelve a registrarla:

```bash
dotnet user-secrets remove "ConnectionStrings:DefaultConnection"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=catalogo_galactico_db;User=galactico_user;Password=SU_CLAVE"
```

---

## Opción B – Docker paso a paso

### Paso 0. Requisitos

- [Docker Desktop](https://www.docker.com/products/docker-desktop/) encendido (*Engine running*) o Docker Engine + plugin Compose en Linux.
- Comprobar en terminal:

```bash
docker --version
docker compose version
```

### Paso 1. Archivos de Docker en el repositorio

| Archivo | Para qué sirve |
| :--- | :--- |
| `Dockerfile` | Construcción en dos etapas (`sdk:10.0` compila, `aspnet:10.0` ejecuta con usuario no-root `$APP_UID`, puerto `8080` y `HEALTHCHECK` en `/health`). |
| `.dockerignore` | Evita copiar `bin/`, `obj/`, `logs/`, `.git/` y `.env` dentro de la imagen. |
| `docker-compose.yml` | Levanta `db` (MySQL 8.4 en el puerto externo `3307`) y `api` (en el `8080`), esperando a que MySQL esté `healthy`. |
| `.env.example` | Plantilla sin valores reales. Se copia a `.env`, el cual está en `.gitignore` y nunca se sube a Git. |

### Paso 2. Crear el archivo `.env` con tus secretos

Copia la plantilla:

```bash
# macOS / Linux
cp .env.example .env

# Windows (PowerShell)
Copy-Item .env.example .env
```

Genera las contraseñas y claves y colócalas en `.env`:

**macOS / Linux:**

```bash
openssl rand -hex 16      # MYSQL_ROOT_PASSWORD
openssl rand -hex 16      # MYSQL_PASSWORD
openssl rand -base64 32   # JWT_CLAVE
openssl rand -base64 32   # CIFRADO_CLAVE
```

**Windows (PowerShell):**

```powershell
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$b16a = New-Object byte[] 16; $rng.GetBytes($b16a); $mysqlRoot = -join ($b16a | ForEach-Object { $_.ToString("x2") })
$b16b = New-Object byte[] 16; $rng.GetBytes($b16b); $mysqlPass = -join ($b16b | ForEach-Object { $_.ToString("x2") })
$b32a = New-Object byte[] 32; $rng.GetBytes($b32a); $jwtClave = [Convert]::ToBase64String($b32a)
$b32b = New-Object byte[] 32; $rng.GetBytes($b32b); $cifClave = [Convert]::ToBase64String($b32b)

@"
MYSQL_ROOT_PASSWORD=$mysqlRoot
MYSQL_PASSWORD=$mysqlPass
JWT_CLAVE=$jwtClave
CIFRADO_CLAVE=$cifClave
ADMIN_EMAIL=admin@galactico.local
ADMIN_PASSWORD=ClaveAdmin123
CORS_ORIGEN=http://localhost:5173
"@ | Set-Content -Path ".env" -Encoding UTF8
```

> Si guardas datos cifrados con una `CIFRADO_CLAVE` y luego la cambias, esos registros ya no se podrán descifrar.

### Paso 3. Construir la imagen

```bash
docker build --platform linux/amd64 -t catalogo-galactico-api:1.0 .
```

Comprueba la imagen generada:

```bash
docker image ls catalogo-galactico-api
```

### Paso 4. Levantar API y MySQL con Docker Compose

```bash
docker compose up -d --build
```

Qué ocurre en orden:

1. Arranca `db` (MySQL 8.4) creando `catalogo_galactico_db` y `galactico_user` con las claves del `.env`.
2. Compose espera a que el `healthcheck` de MySQL marque `healthy`.
3. Arranca `api`, aplica las migraciones pendientes, crea el administrador inicial y escucha en el puerto `8080`.

Verifica que ambos contenedores queden en estado `healthy`:

```bash
docker compose ps
```

### Paso 5. Probar la API en Docker

```bash
curl http://localhost:8080/health
```

Login con el administrador definido en `.env`:

```bash
curl -X POST http://localhost:8080/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"admin@galactico.local","password":"ClaveAdmin123"}'
```

> En Docker la API corre en `Production`, por lo que Swagger queda deshabilitado.

### Paso 6. Logs y depuración

```bash
docker compose logs -f api                                              # logs en vivo de la API
docker compose logs db                                                  # logs de MySQL
docker compose exec api ls /app/logs                                    # archivos de Serilog
docker compose exec db mysql -u galactico_user -p catalogo_galactico_db # consola de MySQL
```

Desde tu computadora, el MySQL del contenedor responde en el puerto **3307** para no interferir con tu MySQL local (`3306`).

### Paso 7. Detener y limpiar

```bash
docker compose down       # detiene y borra los contenedores (conserva datos y logs en volúmenes)
docker compose down -v    # borra también los volúmenes (reinicia MySQL y logs desde cero)
```

> Las variables `MYSQL_*` solo se aplican la primera vez que se crea el volumen `mysql_data`. Si cambias esas contraseñas en `.env`, ejecuta `docker compose down -v` antes de volver a levantar.

### Paso 8. Imagen pública en Docker Hub y despliegue en Render

- **Imagen pública:** `adrianmont/catalogo-galactico-api:1.0`
- **Despliegue en Render:** `https://catalogo-galactico-api.onrender.com/health`

Para descargar y probar la imagen publicada:

```bash
docker pull adrianmont/catalogo-galactico-api:1.0
```

En Render (*Web Service -> Existing Image* con `docker.io/adrianmont/catalogo-galactico-api:1.0` y *Health Check Path* en `/health`), se configuran las variables de entorno:

| Variable | Valor |
| :--- | :--- |
| `PORT` | `8080` |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `Jwt__Clave` | Clave Base64 de 32 bytes |
| `Jwt__Emisor` | `CatalogoGalacticoApi` |
| `Jwt__Audiencia` | `CatalogoGalacticoClientes` |
| `Cifrado__Clave` | Clave Base64 de 32 bytes |
| `Cors__Origenes__0` | Origen permitido (URL del servicio o frontend) |

### Problemas comunes

| Síntoma | Causa / solución |
| :--- | :--- |
| `port is already allocated` (3307 u 8080) | Otro contenedor o programa usa ese puerto. Detenlo o cambia el puerto izquierdo en `docker-compose.yml` (ej. `8081:8080`). |
| `Access denied for user 'galactico_user'` | El volumen de MySQL se creó antes con otra contraseña. Ejecuta `docker compose down -v` y vuelve a levantar. |
| `Jwt:Clave debe estar en Base64` | Genera `JWT_CLAVE` con 32 bytes en Base64 (ver Paso 2). |
| `La clave debe tener 32 bytes` | Genera `CIFRADO_CLAVE` con 32 bytes en Base64 (ver Paso 2). |
| `No hay usuarios y faltan Admin:Email / Admin:Password` | Revisa que `ADMIN_EMAIL` y `ADMIN_PASSWORD` estén completos en `.env`. |
| La API queda `unhealthy` | Revisa el motivo exacto con `docker compose logs api`. |
| Docker no responde (`dockerDesktopLinuxEngine`) | Abre Docker Desktop y espera a que muestre *Engine running* en verde. |

---

## Endpoints principales

| Método | Ruta | Quién puede acceder |
| :--- | :--- | :--- |
| `GET` | `/health` | Cualquiera (sin rate limit) |
| `POST` | `/api/auth/login` | Cualquiera (máx. 5 intentos por minuto por IP) |
| `GET` | `/api/auth/yo` | Con token |
| `GET` | `/api/usuarios` | `Administrador` |
| `GET` | `/api/usuarios/{id}` | El propio usuario o `Administrador` |
| `POST` | `/api/usuarios` | `Administrador` (`rol`: `Administrador` o `Editor`) |
| `GET` | `/api/personajes`, `/api/cards`, `/api/eventos` | Con token |
| `POST / PUT / DELETE` | `/api/personajes`, `/api/cards`, `/api/eventos` | Con token (según rol configurado) |
| `GET / PUT / DELETE` | `/api/naves/{id}` | Dueño de la nave (`UsuarioId`) o `Administrador` (si no, devuelve `403` y registra `Warning`) |
| `POST` | `/api/naves` | Con token (asigna automáticamente el usuario autenticado como dueño) |
| `GET` | `/api/eventos/{id}/despliegue-flota` | Con token |
| `GET` | `/api/personajes/{id}/expediente-piloto` | Con token |
| `GET` | `/api/eventos/{id}/refuerzos-disponibles` | Con token |

Todas las respuestas incluyen la cabecera `X-Correlation-Id` para rastrear la petición en `logs/`. Los errores no controlados devuelven `ProblemDetails` con el `correlationId` sin exponer la pila de llamadas.