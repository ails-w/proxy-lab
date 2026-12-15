# Scope 01: Reenvío mínimo

> Fecha: 2026-12-15. Estado: cerrado.

## 1. Contrato del Scope

- **Criterio de done:** `curl :8080/api/pedidos` devuelve la respuesta del echo. La suite pasa.
- **Evidencia de cierre:** `200` con JSON del echo. `dotnet test` con 7 tests correctos.

## 2. Qué se construyó

Se implementó el núcleo de reenvío, el adaptador HTTP y el cableado de dependencias.

## 3. Flujo Visual

```mermaid
sequenceDiagram
    participant C as curl
    participant K as Kestrel
    participant E as ProxyEndpoint
    participant F as ProxyForwarder
    participant U as Echo

    C->>K: GET /api/pedidos?page=2
    K->>E: HttpContext
    E->>F: ProxyRequest
    F->>U: GET /api/pedidos?page=2
    U-->>F: 200 + JSON
    F-->>E: ProxyResponse
    E->>K: escribe status, headers y cuerpo
    K-->>C: bytes
```

## 4. Decisiones Técnicas

| Decisión | Elegido | Descartado | Razón |
|---|---|---|---|
| Contrato del núcleo | `ProxyRequest` y `ProxyResponse` | Recibir `HttpContext` | El núcleo se prueba sin servidor |
| Interfaz de reenvío | `IProxyForwarder` | Clase concreta | Permite un forwarder falso en test |
| Lectura de respuesta | `ResponseHeadersRead` | Valor por defecto | Evita esperar el cuerpo completo |
| Headers hop-by-hop | Lista de exclusión | Copiar todo | Evita un framing inválido |
| Cliente HTTP | Singleton | Uno por petición | Reutiliza conexiones y evita handshakes |

## 5. Ejemplo Mínimo de Código

```csharp
builder.Services.AddSingleton<HttpClient>();
builder.Services.AddSingleton<IProxyForwarder>(sp =>
    new ProxyForwarder(
        sp.GetRequiredService<HttpClient>(),
        new Uri(builder.Configuration["Upstream:BaseUrl"]!)));

app.UseRouting();
app.MapFallback(context =>
    proxyEndpoint.HandleAsync(context, context.RequestAborted));
```

## 6. Conceptos Clave

- **Adaptador:** clase que traduce entre dos modelos. Ejemplo: `ProxyEndpoint`.
- **Hop-by-hop header:** header válido solo para una conexión.
- **Chunked:** cuerpo dividido en trozos. Cada trozo lleva su tamaño.
- **Pool:** conexiones TCP libres que se reutilizan.
- **Handshake:** saludo inicial de TCP. Cuesta un viaje de ida y vuelta.
- **`ResponseHeadersRead`:** `HttpClient` retorna con los headers. No espera el cuerpo.
- **Proyección:** copiar solo los campos necesarios de un objeto.

## 7. Evidencia de Done

```text
$ dotnet test
Superado: 7, Con error: 0.

$ curl -i "http://localhost:8080/api/pedidos?page=2"
HTTP/1.1 200 OK
Content-Type: application/json; charset=utf-8

{"upstream":"echo","method":"GET","path":"/api/pedidos"}
```

## 8. Trampa Real / Bug Resuelto

- **Error:** `200` con cuerpo vacío. curl reportó `invalid chunk size`.
- **Causa:** el proxy copió `Transfer-Encoding: chunked` del echo. Kestrel asumió que el framing ya estaba aplicado.
- **Solución:** eliminar los headers hop-by-hop al copiar la respuesta.
- **Regla para el futuro:** cada conexión aplica su propio framing.

- **Error:** `Class fixture type 'ProxyFactory' may only define a single public constructor`.
- **Causa:** xUnit construye la fixture por reflexión. Exige un solo constructor público.
- **Solución:** dejar un solo constructor en `ProxyFactory`.
- **Regla para el futuro:** una fixture de xUnit tiene un contrato propio.

- **Error:** `You must install or update .NET`. Faltaba `Microsoft.NETCore.App 10.0.16`.
- **Causa:** paquetes de Arch desalineados por una actualización parcial.
- **Solución:** instalar el conjunto `-10.0` en una sola transacción.
- **Regla para el futuro:** en Arch, solo `-Syu`. Nunca actualizaciones parciales.
