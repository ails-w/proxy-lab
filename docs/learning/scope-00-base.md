# Scope 00: Base ejecutable

> Fecha: 2026-12-01. Estado: cerrado.

## 1. Contrato del Scope

- **Criterio de done:** dos servidores responden en red real y la suite de test pasa.
- **Evidencia de cierre:** `dotnet test` con 1 test correcto y dos `curl` con `200`.

## 2. Qué se construyó

Se creó una solución con un proxy mínimo, un upstream de prueba y un proyecto de test.

## 3. Flujo Visual

```mermaid
flowchart LR
    C["curl"] --> P["Proxy :8080<br/>GET /"]
    C --> E["Echo :5001<br/>GET / y /health"]
```

## 4. Decisiones Técnicas

| Decisión | Elegido | Descartado | Razón |
|---|---|---|---|
| Formato de solución | `.slnx` | `.sln` | Es el formato por defecto de .NET 10 |
| Plantilla web | `web` | `webapi` | Superficie mínima. Sin controladores ni Swagger |
| Versión de Mvc.Testing | `10.0.1` | `11.0.0` | La 11 exige `net11.0`. Incompatible con `net10.0` |
| Puertos | `8080` y `5001` | Puertos aleatorios | Determinismo en comandos y documentación |

## 5. Ejemplo Mínimo de Código

```cs
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => "ProxyLab ok");

app.Run();

public partial class Program { }
```

## 6. Conceptos Clave

- **Kestrel:** servidor HTTP de ASP.NET Core. Convierte sockets en `HttpContext`.
- **Socket:** extremo de comunicación. En Linux es un descriptor de archivo.
- **Endpoint:** combinación de método y ruta. Ejemplo: `GET /health`.
- **Restore:** descarga de paquetes NuGet hacia la caché global.
- **TestServer:** servidor en memoria para tests. No abre puertos.

## 7. Evidencia de Done

```text
$ dotnet build
Compilación correcta. 0 advertencias, 0 errores.

$ dotnet test
Superado: 1, Con error: 0.

$ curl -v http://localhost:8080/
< HTTP/1.1 200 OK
ProxyLab ok

$ curl -i http://localhost:5001/health
HTTP/1.1 200 OK
Content-Length: 0

$ ss -ltnp | grep -E '8080|5001'
LISTEN 127.0.0.1:8080  users:(("Proxy",...))
LISTEN 127.0.0.1:5001  users:(("Upstream.Echo",...))
```

## 8. Trampa Real / Bug Resuelto

- **Error:** `NU1202: El paquete Microsoft.AspNetCore.Mvc.Testing 11.0.0 no es compatible con net10.0`.
- **Causa:** NuGet instaló la última versión. Esa versión requiere `net11.0`.
- **Solución:** fijar `--version 10.0.1`.
- **Regla para el futuro:** la versión del paquete debe coincidir con el Target Framework.

- **Error:** `curl http://localhost:5050` devolvió conexión rehusada.
- **Causa:** puerto equivocado. El proxy escucha en `8080`.
- **Solución:** corregir el puerto.
- **Regla para el futuro:** verificar el puerto con `ss -ltnp` antes de probar.

