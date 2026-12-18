# Scope 02: Streaming

> Fecha: 2026-12-18. Estado: cerrado.

## 1. Contrato del Scope

- **Criterio de done:** un `POST` de 10 MiB llega intacto. Una descarga de 50 MiB no consume 50 MiB de RAM en el proxy. Un test verifica que no hay materialización.
- **Evidencia de cierre:** `dotnet test` con 19 tests aprobados. `POST` con hash SHA-256 igual. Descarga de 50 MiB con `size_download=52428800` y delta de RSS de `4824 KB` en el proxy.

## 2. Qué se construyó

El scope añade streaming de cuerpos en request y response, verificación de integridad en `Upstream.Echo`, liberación determinista de la respuesta y tests de streaming.

## 3. Flujo Visual

```mermaid
sequenceDiagram
    participant C as Cliente
    participant K as Kestrel
    participant E as ProxyEndpoint
    participant F as ProxyForwarder
    participant U as Upstream.Echo
    participant R as ResponseOwnedStream

    C->>K: POST /echo con body
    K->>E: HttpContext
    E->>F: ProxyRequest con stream
    F->>U: POST /echo con StreamContent
    U->>U: Lee en bloques de 64 KB
    U-->>F: JSON con length y sha256
    F->>R: Envuelve stream y respuesta
    F-->>E: ProxyResponse
    E->>R: CopyToAsync en bloques
    R-->>E: Bytes del upstream
    E->>K: Escribe los bloques al cliente
    E->>R: DisposeAsync en finally
    R->>R: Libera HttpResponseMessage
```

`POST /echo` lee el body en bloques y devuelve longitud y SHA-256. `GET /download?bytes=N` escribe un patrón en bloques de 64 KB. El proxy copia la respuesta por bloques y libera el stream en `finally`.

## 4. Decisiones Técnicas

| Decisión | Elegido | Descartado | Razón |
|---|---|---|---|
| Detección de body | `ContentLength > 0` o `Transfer-Encoding` | Solo `ContentLength > 0` | Chunked no tiene `Content-Length`. |
| Framing en salida | No copiar `Content-Length` ni `Transfer-Encoding` | Copiar todos los headers | Cada conexión necesita su propia framing. |
| Verificación de integridad | Longitud y SHA-256 incremental en Echo | Devolver el body completo | Recibo pequeño sin materializar el cuerpo. |
| Descarga grande | Buffer de 64 KB y bucle de escritura | Armar 50 MiB en memoria | Mantiene la RAM acotada con backpressure. |
| Propiedad de la respuesta | `ResponseOwnedStream` que envuelve stream y `HttpResponseMessage` | Perder la referencia o usar `using` en `ForwardAsync` | `using` cerraría el stream antes de copiarlo. |
| Cancelación | Pasar `RequestAborted` a lectura y escritura | Ignorar la cancelación | El bucle se detiene si el cliente corta. |
| Pruebas de streaming | Streams controlados con `TaskCompletionSource` | Leer todo el cuerpo en el test | Prueba que el primer bloque llega antes del final. |
| Tests de Echo | `WebApplicationFactory` con alias `EchoApp` | Probar solo helpers | Verifica rutas y respuestas HTTP reales en memoria. |

## 5. Ejemplo Mínimo de Código

```csharp
var hasBody = request.ContentLength is > 0
    || request.Headers.ContainsKey("Transfer-Encoding");
Body = hasBody ? request.Body : null;

// ProxyForwarder.ForwardAsync
if (FramingHeaders.Contains(name)) continue;

return new ProxyResponse
{
    StatusCode = (int)response.StatusCode,
    Headers = headers,
    Body = new ResponseOwnedStream(responseBody, response)
};
```

## 6. Conceptos Clave

- **Stream:** flujo de bytes que se lee o escribe por partes.
- **Materializar:** guardar todo el cuerpo en memoria.
- **Backpressure:** el productor espera cuando el consumidor escribe lento.
- **Chunked:** cuerpo en trozos sin `Content-Length`.
- **Framing:** regla que marca dónde empieza y termina el body de cada conexión.
- **SHA-256:** huella de los bytes que permite comparar contenido.
- **Hash incremental:** actualiza el hash con cada bloque leído. No guarda el cuerpo.
- **RSS:** memoria residente del proceso en RAM.
- **Delta de RSS:** diferencia entre el pico durante una descarga y la línea base.
- **`RequestAborted`:** señal de Kestrel cuando el cliente cancela o corta la conexión.
- **Cancelación cooperativa:** la operación debe revisar el token y detenerse.
- **Disposición determinista:** liberar los recursos al terminar la operación, sin esperar al recolector de basura.

## 7. Evidencia de Done

```text
$ dotnet build
Compilación correcta.
0 Advertencia(s)
0 Errores

$ dotnet test
Correctas! - Con error: 0, Superado: 19, Omitido: 0, Total: 19

$ POST /echo (10 MiB)
length: OK (10485760)
sha256: OK (cfffcaada1a5d0ac423b679315eea3d3065d68d02cfac6a877e8e8fda1cecd1a)

$ GET /download?bytes=52428800
download=52428800 status=200 time=10.019459

RSS proxy: base=81992KB pico=86816KB delta=4824KB
RSS echo: base=90524KB pico=96792KB delta=6268KB
```

## 8. Trampa Real / Bug Resuelto

- **Error:** el `POST` chunked perdía el body. `ProxyRequest.Body` quedaba en `null`.
- **Causa:** la condición solo miraba `ContentLength > 0`. Chunked tiene `ContentLength == null`.
- **Solución:** detectar body por `ContentLength > 0` o `Transfer-Encoding`.
- **Regla para el futuro:** un `Content-Length` ausente no significa que no haya body.

- **Error:** `Content-Length` y `Transfer-Encoding` se reenviaban al upstream.
- **Causa:** el forwarder copiaba todos los headers del cliente.
- **Solución:** omitir los headers de framing. `HttpClient` crea la framing de salida.
- **Regla para el futuro:** cada conexión tiene su propia framing.

- **Error:** liberar solo el stream del cuerpo dejaba `HttpResponseMessage` sin liberar.
- **Causa:** `ProxyForwarder` perdía la referencia a la respuesta completa.
- **Solución:** `ResponseOwnedStream` guarda stream y respuesta, y libera la respuesta al liberarse.
- **Regla para el futuro:** quien es dueño del stream de la respuesta es dueño de la respuesta completa.

- **Error:** `Assert.Same` fallaba al comparar el stream original con el devuelto por `ReadAsStreamAsync`.
- **Causa:** `HttpContent.ReadAsStreamAsync` devuelve un envoltorio `ReadOnlyStream`.
- **Solución:** probar el comportamiento incremental y no la identidad del objeto.
- **Regla para el futuro:** en tests de streaming, medimos cuándo llegan los bytes.
