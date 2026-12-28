# Mini SIGIC

Mini SIGIC es un proyecto personal de aprendizaje orientado al desarrollo de una aplicación web para gestionar incidencias comunitarias. Permite aplicar conceptos de desarrollo full stack, bases de datos, autenticación, autorización y pruebas de integración.

## Tecnologías

- Frontend: Angular, TypeScript y HTML/CSS.
- Backend: C# y ASP.NET Core (.NET 10).
- Base de datos: SQLite y Entity Framework Core.
- Pruebas: xUnit.

## Funcionalidades

- Registro de usuarios, inicio y cierre de sesión.
- Persistencia de la sesión mediante cookies.
- Creación, consulta, edición y eliminación de incidencias.
- Filtrado por ubicación y estado.
- Gestión de estados: Pendiente, En atención y Resuelta.
- Control de permisos para los roles Residente y Administrador.

## Estructura

```text
Mini SIGIC/
├── MiniSigicApi/     # Backend y acceso a datos
├── mini-sigic-web/  # Frontend
└── README.md
```

## Ejecución local

Requisitos: SDK de .NET 10, Node.js y npm.

### Backend

Desde la carpeta principal:

```powershell
cd MiniSigicApi
dotnet restore
dotnet ef database update
dotnet run
```

La API se ejecuta en `http://localhost:5178` en la configuración local utilizada durante el desarrollo. Si falta la herramienta de migraciones, instala `dotnet-ef` en una versión compatible con Entity Framework Core 10.

### Frontend

Abre otra terminal desde la carpeta principal:

```powershell
cd mini-sigic-web
npm install
npm start -- --proxy-config src/proxy.conf.json
```

Abre `http://localhost:4200`. El proxy redirige las solicitudes `/api` al backend.

## Endpoints de la API

| Método | Ruta | Descripción |
|---|---|---|
| POST | /api/auth/registro | Registrar un residente |
| POST | /api/auth/login | Iniciar sesión |
| GET | /api/auth/me | Consultar la sesión actual |
| POST | /api/auth/logout | Cerrar sesión |
| GET | /api/incidencias | Consultar y filtrar incidencias |
| GET | /api/incidencias/{id} | Consultar una incidencia |
| POST | /api/incidencias | Crear una incidencia |
| PUT | /api/incidencias/{id} | Editar descripción y ubicación |
| PATCH | /api/incidencias/{id}/estado | Cambiar estado (Administrador) |
| DELETE | /api/incidencias/{id} | Eliminar incidencia (Administrador) |

## Seguridad

- Las contraseñas se almacenan como hashes, no como texto plano.
- La autenticación utiliza cookies HttpOnly.
- La API valida los permisos por rol, independientemente de los controles visibles en Angular.
- La protección CSRF rechaza solicitudes que requieren un token válido cuando este falta o es incorrecto.
- El inicio de sesión está limitado a cinco solicitudes por minuto por IP, mediante una ventana fija local. Cuando se supera el límite, la API devuelve HTTP 429.

## Pruebas

Se realizaron 13 pruebas de integración automatizadas con xUnit, utilizando una base SQLite de prueba aislada.

Para ejecutarlas, abre una terminal en el directorio del proyecto de pruebas y ejecuta:

```powershell
dotnet test
```

Resultado verificado: 13 pruebas aprobadas.

También se comprobó manualmente el flujo de inicio de sesión, la diferencia de permisos entre Residente y Administrador, y el límite de intentos de autenticación.

## Estado del proyecto

Proyecto funcional en entorno local. El propósito es demostrar los fundamentos de una aplicación full stack y de seguridad web; no está presentado como un sistema listo para producción.
