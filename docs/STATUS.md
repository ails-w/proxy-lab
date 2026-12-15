# STATUS.md — Tablero de Scopes

## Estado Actual

- **Scope Activo:** Scope 02 — Streaming.
- **Siguiente paso inmediato:** Escribir el test de cuerpo grande que falla y copiar los cuerpos por stream.
- **Bloqueos / Pendientes:** Ninguno.

---

## Reglas del Mapa

1. Cada scope termina con el sistema funcionando.
2. Un concepto nuevo por scope.
3. El done se verifica con un comando.

Total: 9 scopes. Una sesión por scope.

---

## Relación entre Scopes

```mermaid
flowchart LR
    S00["00 Base"] --> S01["01 Reenvío"]
    S01 --> S02["02 Streaming"]
    S01 --> S03["03 Headers"]
    S01 --> S04["04 Round robin"]
    S04 --> S05["05 Health"]
    S04 --> S06["06 Timeouts"]
    S04 --> S07["07 Observabilidad"]
    S05 --> S08["08 Dashboard"]
    S07 --> S08
```

| Scope | Depende de | Habilita | Motivo de la dependencia |
|---|---|---|---|
| 00 | — | 01 | Sin solución no hay código |
| 01 | 00 | 02, 03, 04 | El reenvío es el camino crítico |
| 02 | 01 | — | El cuerpo necesita un flujo que reenviar |
| 03 | 01 | — | Los headers viajan con la request |
| 04 | 01 | 05, 06, 07 | Sin varios upstreams no hay selección |
| 05 | 04 | 08 | La salud filtra la selección |
| 06 | 04 | — | Los errores dependen del upstream elegido |
| 07 | 04 | 08 | Las métricas se agrupan por upstream |
| 08 | 05, 07 | — | El dashboard pinta estado y métricas |

Los scopes 02, 03 y 06 no habilitan a nadie. Son calidad. Pueden moverse de orden sin romper el mapa.

---

## Mapa de Scopes

### [x] Scope 00 — Base ejecutable

- **Construye:** solución `ProxyLab.sln`, `Proxy` en `:8080`, `Upstream.Echo` en `:5001`, `Proxy.Tests`. El proxy devuelve texto fijo.
- **Done:** `dotnet build` sin warnings. `dotnet test` verde. `curl :8080` devuelve el texto fijo. `curl :5001/health` devuelve `200`.
- **Aprendes:** estructura de solución .NET, Kestrel, proyecto de test.

### [x] Scope 01 — Reenvío mínimo

- **Construye:** `ProxyEndpoint` como fallback, `ProxyRequest`, `ProxyResponse`, `ProxyForwarder`. Un upstream fijo.
- **Done:** `curl :8080/api/pedidos` devuelve la respuesta del echo. El echo registra el `Host`. Un test de integración pasa.
- **Aprendes:** routing, `MapFallback`, `HttpClient`, inyección de dependencias.

### [ ] Scope 02 — Streaming

- **Construye:** copia de cuerpos por stream. Sin buffers intermedios.
- **Done:** un `POST` de 10 MB llega intacto. Una descarga de 50 MB no sube la RAM. Un test verifica que no hay materialización.
- **Aprendes:** streams, backpressure, el coste de bufferizar.

### [ ] Scope 03 — Headers correctos

- **Construye:** filtro de headers hop-by-hop, reescritura de `Host`, cabeceras `X-Forwarded-*`, copia de headers de respuesta.
- **Done:** el echo no recibe `Connection`. Recibe `X-Forwarded-For`. Un test unitario cubre los siete headers hop-by-hop.
- **Aprendes:** semántica HTTP, RFC 9110, qué es un salto.

### [ ] Scope 04 — Round robin

- **Construye:** `UpstreamRegistry` desde configuración, `IUpstreamSelector`, `RoundRobinSelector` con índice atómico.
- **Done:** 9 requests se reparten 3/3/3. Un test con `new` pasa sin servidor. Un test de 100 hilos no pierde turnos.
- **Aprendes:** interfaces como contrato, inyección de dependencias, operaciones atómicas.

### [ ] Scope 05 — Health checks

- **Construye:** `UpstreamHealthMonitor` como `BackgroundService`, endpoint `/health` en el echo, filtro por estado en la selección.
- **Done:** al matar un upstream deja de recibir tráfico en 5 segundos. Al levantarlo vuelve. Un test simula transiciones.
- **Aprendes:** `BackgroundService`, `CancellationToken`, máquina de estados.

### [ ] Scope 06 — Timeouts y errores

- **Construye:** timeout de conexión y de respuesta, mapeo a `502`, `503` y `504`, propagación de cancelación.
- **Done:** upstream dormido devuelve `504`. Upstream apagado devuelve `502`. Sin upstream sano devuelve `503`. Cliente cancela y el upstream se cancela.
- **Aprendes:** `ConnectTimeout`, `TaskCanceledException`, cancelación cooperativa.

### [ ] Scope 07 — Observabilidad

- **Construye:** log estructurado por request, `ProxyMetrics` con contadores por upstream.
- **Done:** cada request produce una línea con upstream, duración y status. Tras 100 requests la suma es 100. Los contadores sobreviven a la concurrencia.
- **Aprendes:** `ILogger`, logging estructurado, `Stopwatch`, contadores thread-safe.

### [ ] Scope 08 — Dashboard

- **Construye:** Razor Page en `/dashboard`, `DashboardModel` con registry y métricas, vista con tabla de upstreams.
- **Done:** la página muestra los tres upstreams, su estado, requests y errores. Recargar refleja cambios reales.
- **Aprendes:** Razor Pages, `PageModel`, inyección de dependencias en vistas, separación de planos.

---

## Fuera del MVP

Reintentos, circuit breaker, WebSockets, TLS, HTTP/2, consistent hashing y autenticación.
Cada uno es un scope post-MVP. No entra hasta cerrar el 08.
