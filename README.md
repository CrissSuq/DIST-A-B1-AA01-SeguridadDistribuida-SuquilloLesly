# Sistema Distribuido de Autenticación y Seguridad

Módulo distribuido de identidad, autenticación, gestión de perfiles y notificaciones por correo electrónico desarrollado con **ASP.NET Core Web API (.NET 10)**, **Entity Framework Core**, **SQL Server (LocalDB)**, **ASP.NET Core Identity**, **JWT Bearer**, **Google OpenID Connect** e **`IHttpClientFactory`**.

## Arquitectura

```mermaid
flowchart LR
    Cliente["Cliente / Navegador / Postman"] -->|"HTTPS + JWT / OIDC"| Auth["Auth.Api (7001)"]
    Cliente -->|"HTTPS + JWT"| Usuarios["Usuarios.Api (7002)"]
    Auth -->|"EF Core"| AuthDB[("AuthDB")]
    Usuarios -->|"EF Core"| UsuariosDB[("UsuariosDB")]
    Notif -->|"EF Core"| NotifDB[("NotificacionesDB")]
    Auth -->|"IHttpClientFactory + X-Service-Key"| Usuarios
    Auth -->|"IHttpClientFactory + X-Service-Key"| Notif["Notificaciones.Api (7003)"]
    Usuarios -->|"IHttpClientFactory + X-Service-Key"| Notif
    Notif -->|"SMTP (MailKit)"| Gmail["Servidor SMTP Real"]
```

### Microservicios y puertos

| Proyecto | Puerto HTTPS | Base de datos | Responsabilidad |
| :--- | :--- | :--- | :--- |
| `Auth.Api` | `https://localhost:7001` | `AuthDB` | Registro, login local, Google OIDC, emisión de JWT, tokens de recuperación y administración de roles/cuentas. |
| `Usuarios.Api` | `https://localhost:7002` | `UsuariosDB` | Creación y consulta/edición de perfiles propios con validación JWT y control de propiedad. |
| `Notificaciones.Api` | `https://localhost:7003` | `NotificacionesDB` | Envío real de correos vía SMTP (`MailKit`) y registro de bitácora sin almacenar tokens. |

---

## Flujos distribuidos documentados

1. **Registro de Cliente**
   - **Iniciadora:** `Auth.Api` (`POST /api/auth/registro`) -> **Receptora:** `Usuarios.Api` (`POST /api/perfiles/interno`) y `Notificaciones.Api` (`POST /api/notificaciones/enviar`).
   - **DTO:** `{ nombreCompleto, correo, contrasena, confirmarContrasena, telefono, direccion }`.
   - **Respuesta esperada:** `201 Created` con `usuarioId`, `correo`, `rol: "Cliente"`.
   - **Manejo de errores:** Si `Usuarios.Api` falla o excede el timeout (`TaskCanceledException`), `Auth.Api` elimina el usuario recién creado en `AuthDB` (compensación) y devuelve `408` o `503`.

2. **Inicio de sesión local**
   - **Endpoint:** `Auth.Api` (`POST /api/auth/login`).
   - **DTO:** `{ correo, contrasena }`.
   - **Respuesta esperada:** `200 OK` con JWT firmado, expiración y roles; `401` genérico si falla; `423` tras 3 intentos fallidos; `403` si la cuenta está deshabilitada.

3. **Acceso con Google (OpenID Connect)**
   - **Flujo navegador:** `GET /api/auth/google-login` -> Google OAuth (`openid`, `email`, `profile`) -> `GET /api/auth/google-callback` -> redirección a `/index.html#token=...` con JWT local.
   - **Validación por ID Token:** `POST /api/auth/google-validar-externo` valida `aud`, `iss`, `email_verified` y `sub`. Nunca asigna rol `Administrador` ni vincula automáticamente cuentas locales existentes por coincidencia de correo.

4. **Recuperación y restablecimiento de contraseña**
   - **Iniciadora:** `Auth.Api` (`POST /api/auth/recuperar-contrasena`) -> **Receptora:** `Notificaciones.Api` (`POST /api/notificaciones/enviar`).
   - **Respuesta esperada:** `200 OK` genérico sin revelar si el correo existe. Si `Notificaciones.Api` cae o hace timeout, devuelve `503` o `408` sin exponer tokens ni enlaces.
   - **Restablecimiento:** `POST /api/auth/restablecer-contrasena` con `{ correo, token, nuevaContrasena, confirmarNuevaContrasena }`.

5. **Gestión de perfil**
   - **Endpoints en `Usuarios.Api`:** `GET /api/perfiles/mio`, `PUT /api/perfiles/mio`, `GET /api/perfiles/{usuarioId}` (`403 Forbidden` si un `Cliente` consulta un perfil ajeno).
   - Al actualizar el perfil, `Usuarios.Api` notifica a `Notificaciones.Api` vía `IHttpClientFactory`.

6. **Administración (`Administrador`)**
   - **Endpoints en `Auth.Api`:** `GET /api/admin/usuarios`, `PUT /api/admin/usuarios/{id}/rol`, `PUT /api/admin/usuarios/{id}/estado`.
   - Protege que no se pueda deshabilitar ni quitar el rol al último `Administrador` activo.

---

## Configuración de Secretos (User Secrets)

Ningún secreto se almacena en el repositorio. Configura `User Secrets` en cada proyecto antes de ejecutar:

### `Auth.Api`
```json
{
  "Jwt": {
    "Key": "TU_CLAVE_JWT_DE_AL_MENOS_32_CARACTERES"
  },
  "ServiceAuth": {
    "ApiKey": "CLAVE_COMPARTIDA_ENTRE_SERVICIOS"
  },
  "Authentication": {
    "Google": {
      "ClientId": "TU_GOOGLE_CLIENT_ID",
      "ClientSecret": "TU_GOOGLE_CLIENT_SECRET"
    }
  },
  "SeedAdmin": {
    "Email": "admin@comercial.local",
    "Password": "TuPasswordSeguro123!",
    "NombreCompleto": "Administrador Principal"
  }
}
```

### `Usuarios.Api`
```json
{
  "Jwt": {
    "Key": "TU_CLAVE_JWT_DE_AL_MENOS_32_CARACTERES"
  },
  "ServiceAuth": {
    "ApiKey": "CLAVE_COMPARTIDA_ENTRE_SERVICIOS"
  }
}
```

### `Notificaciones.Api`
```json
{
  "Smtp": {
    "User": "tu_correo@gmail.com",
    "Password": "tu_app_password_smtp",
    "FromEmail": "tu_correo@gmail.com"
  },
  "ServiceAuth": {
    "ApiKey": "CLAVE_COMPARTIDA_ENTRE_SERVICIOS"
  }
}
```

---

## Configuración de Google Cloud OAuth (sin secretos)

1. Crear proyecto en Google Cloud Console.
2. Configurar la pantalla de consentimiento OAuth (tipo Externo, usuario de prueba).
3. Crear credenciales **ID de cliente de OAuth** (Aplicación web).
4. Agregar como URI de redirección autorizada:
   - `https://localhost:7001/signin-google`
5. Guardar el `ClientId` y `ClientSecret` en `User Secrets` de `Auth.Api`.

---

## Base de datos y ejecución

1. Ejecutar `Scripts/crear_bases.sql` en `(localdb)\MSSQLLocalDB` para crear `UsuariosDB` y `NotificacionesDB`.
2. Aplicar migraciones de `Auth.Api` para `AuthDB`:
   ```powershell
   dotnet ef database update --project Auth.Api
   ```
3. Iniciar los 3 proyectos simultáneamente en Visual Studio (**Varios proyectos de inicio**).
4. Probar el flujo de Google y restablecimiento en `https://localhost:7001/index.html` y los 16 casos de prueba con la colección en `Postman/SistemaSeguridadDistribuida.postman_collection.json`.
