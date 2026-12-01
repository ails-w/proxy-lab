# PROJECT.md — ProxyLab

> Estado: MVP en diseño. Runtime: .NET 10. Última actualización: 2026-12-01.

## 1. Propósito

ProxyLab es un proxy reverso didáctico. Recibe tráfico HTTP. Elige un upstream. Reenvía la request. Devuelve la respuesta.
El proyecto enseña redes y backend .NET. El objetivo es entender el camino crítico de una request. El objetivo no es competir con Nginx.

## 2. Alcance del MVP

El MVP debe completarse. El MVP debe funcionar de punta a punta. Cada item es observable con `curl` o con el dashboard.

### Dentro del MVP

| Capacidad | Resultado observable |
|---|---|
| Reenvío HTTP | `curl` contra el proxy devuelve la respuesta de un upstream |
| Streaming | Una descarga de 50 MB no consume 50 MB de RAM en el proxy |
| Selección de upstream | Round robin reparte requests entre N upstreams |
| Health check | Un upstream caído deja de recibir tráfico |
| Timeouts | Upstream lento devuelve `504`. Upstream caído devuelve `502` |
| Headers | El upstream recibe `Host`, `X-Forwarded-For`, `X-Forwarded-Proto` correctos |
| Logs | Cada request registra upstream, duración y status |
| Dashboard | Página Razor muestra estado y contadores por upstream |
| Tests | `dotnet test` pasa en verde |

### Fuera del MVP

- WebSocket y Server-Sent Events.
- HTTP/2 y terminación TLS.
- Reintentos y circuit breaker.
- Consistent hashing y sticky sessions.
- Configuración en caliente sin reinicio.
- Persistencia en base de datos.
- Autenticación del dashboard.
- Métricas Prometheus y trazas OpenTelemetry.

Cada item fuera del MVP tiene una razón. El MVP primero demuestra el camino crítico. Después se añade resiliencia.

## 3. Arquitectura

El sistema tiene dos planos y un núcleo. Esta separación es la decisión central del proyecto.

| Parte | Función | Tecnología |
|---|---|---|
| Data plane | Mueve bytes de cliente a upstream y de vuelta | Endpoint de fallback + `HttpClient` + streaming |
| Control plane | Observa el sistema. Muestra estado y contadores | Razor Pages |
| Núcleo | Elige upstream, registra salud, decide | Clases sin dependencia de ASP.NET |

```mermaid
flowchart LR
    C["Cliente"] -->|"HTTP :8080"| K["Kestrel"]
    K --> R["Routing"]
    R -->|"ruta /dashboard"| CP["DashboardModel<br/>Razor Page"]
    R -->|"ruta no encontrada"| DP["ProxyEndpoint<br/>data plane"]
    DP --> F["ProxyForwarder"]
    F --> S["IUpstreamSelector"]
    S --> REG["UpstreamRegistry"]
    F --> U1["Upstream 1<br/>:5001"]
    F --> U2["Upstream 2<br/>:5002"]
    F --> U3["Upstream 3<br/>:5003"]
    CP --> REG
    HM["UpstreamHealthMonitor<br/>BackgroundService"] --> REG
```

### Regla de dependencias

Las flechas apuntan hacia dentro. El núcleo no conoce a los adaptadores.

```mermaid
flowchart LR
    subgraph Adaptadores
        E["ProxyEndpoint<br/>data plane"]
        V["DashboardModel<br/>control plane"]
    end
    subgraph Nucleo
        F["ProxyForwarder"]
        S["IUpstreamSelector"]
        R["UpstreamRegistry"]
    end
    E --> F
    V --> R
    F --> S --> R
```

El núcleo no referencia `Microsoft.AspNetCore.*`. Tampoco recibe `HttpContext`.
`ProxyForwarder` recibe un `ProxyRequest`. Devuelve un `ProxyResponse`.
El adaptador traduce entre `HttpContext` y esas dos clases.

Consecuencia: puedes probar el forwarding con `new`. Sin servidor. Sin mocks de framework.

### Por qué Razor Pages y no MVC

Un controlador MVC exige rutas declaradas. Agrupa acciones de varios temas en una clase. Crece sin control.
Un proxy no tiene vistas en el data plane. Debe aceptar cualquier ruta y cualquier método.

La solución divide responsabilidades:

- **Control plane usa Razor Pages.** El dashboard tiene una ruta fija: `/dashboard`. Una página, un `DashboardModel`. Sin controladores.
- **Data plane usa un endpoint de fallback.** Captura toda request sin ruta. Reenvía sin conocer rutas.
- **La lógica vive en el núcleo.** Ni la página ni el endpoint contienen reglas de selección.

### Punto de unión entre planos

```csharp
app.UseRouting();
app.MapRazorPages();                          // Control plane. Ruta fija.
app.MapFallback(proxyEndpoint.ForwardAsync);  // Data plane. Última opción.
```

`MapFallback` registra un endpoint con la prioridad más baja. Routing lo ejecuta solo si ninguna página coincide.
Si la ruta coincide con una página, el proxy no se ejecuta. Si no coincide, el proxy reenvía.

**Trampa:** no pongas `UseMiddleware<...>()` después de `MapRazorPages()`. Ese middleware corre antes de los endpoints. Terminaría capturando también el dashboard.
Un middleware no puede distinguir "ruta no encontrada" con fiabilidad. `MapFallback` sí.

### Organización por features

Cada scope vive en una carpeta. La carpeta contiene endpoint, lógica y test juntos.

```
Features/
├── ForwardRequest/
├── SelectUpstream/
└── Dashboard/
```

Esto es una rebanada vertical. Una feature se lee completa en un solo lugar.
No reorganices por capas (`Controllers/`, `Services/`, `Repositories/`). Ese orden dispersa la feature.

## 4. Ciclo de una request

```mermaid
sequenceDiagram
    participant C as Cliente
    participant P as ProxyForwarder
    participant S as Selector
    participant U as Upstream

    C->>P: GET /api/pedidos
    P->>P: Validar límites. Quitar headers hop-by-hop.
    P->>S: Pedir upstream sano
    S-->>P: Upstream 2
    P->>U: GET /api/pedidos (Host reescrito)
    Note over P,U: Timeout de conexión y de respuesta
    U-->>P: 200 OK (stream)
    P->>P: Copiar status y headers
    P->>P: Registrar upstream, duración y status
    P-->>C: 200 OK (stream)
```

Puntos de fallo que el proxy debe cubrir:

| Punto | Falla | Respuesta del proxy |
|---|---|---|
| Selección | Ningún upstream sano | `503 Service Unavailable` |
| Conexión | Upstream caído | `502 Bad Gateway` |
| Respuesta | Upstream lento | `504 Gateway Timeout` |
| Cliente | Cliente cancela | Cancelar la petición al upstream |

**Trampa:** `HttpClient` lanza `TaskCanceledException` en dos casos. Un timeout del proxy. Una cancelación del cliente.
Distingue ambos con `cancellationToken.IsCancellationRequested`. Timeout devuelve `504`. Cancelación del cliente no devuelve respuesta.

## 5. Componentes

| Componente | Archivo previsto | Responsabilidad |
|---|---|---|
| `ProxyEndpoint` | `Features/ForwardRequest/ProxyEndpoint.cs` | Adaptador. Traduce `HttpContext` a `ProxyRequest` y de vuelta |
| `ProxyRequest` | `Features/ForwardRequest/ProxyRequest.cs` | Datos de entrada del núcleo. Sin ASP.NET |
| `ProxyResponse` | `Features/ForwardRequest/ProxyResponse.cs` | Datos de salida del núcleo. Sin ASP.NET |
| `ProxyForwarder` | `Features/ForwardRequest/ProxyForwarder.cs` | Orquesta el reenvío de una request |
| `IUpstreamSelector` | `Features/SelectUpstream/IUpstreamSelector.cs` | Contrato de selección |
| `RoundRobinSelector` | `Features/SelectUpstream/RoundRobinSelector.cs` | Reparte en orden circular |
| `UpstreamRegistry` | `Features/SelectUpstream/UpstreamRegistry.cs` | Lista de upstreams y su estado |
| `UpstreamHealthMonitor` | `Features/SelectUpstream/UpstreamHealthMonitor.cs` | Consulta `/health` cada N segundos |
| `DashboardModel` | `Features/Dashboard/Index.cshtml.cs` | Prepara el modelo de la página |
| `ProxyMetrics` | `Shared/Observability/ProxyMetrics.cs` | Contadores en memoria por upstream |
| `Upstream.Echo` | `src/Upstream.Echo/` | Backend falso. Devuelve su id y los headers recibidos |

Un contrato es una interfaz. Permite cambiar la estrategia sin tocar el proxy.
`IUpstreamSelector` es un puerto. `RoundRobinSelector` es un adaptador del puerto.

## 6. Invariantes

Una invariante es una condición que siempre se cumple. Un test la verifica.

1. **El proxy no bufferiza cuerpos.** Copia el stream de entrada al de salida.
2. **El proxy elimina headers hop-by-hop.** Ejemplos: `Connection`, `Keep-Alive`, `Transfer-Encoding`, `Upgrade`.
3. **El proxy reescribe `Host`.** Añade `X-Forwarded-Host` con el valor original.
4. **El proxy propaga `CancellationToken`.** Si el cliente cancela, la petición al upstream se cancela.
5. **Cada request produce un log estructurado.** Campos: upstream, duración, status.
6. **Un upstream no sano no recibe tráfico.** La selección filtra por estado.
7. **Todo cambio de comportamiento tiene test.** Sin test, el cambio no entra.

## 7. Stack

| Capa | Herramienta | Versión |
|---|---|---|
| Runtime | .NET SDK | 10.0 |
| Servidor | Kestrel + ASP.NET Core | 10.0 |
| Cliente HTTP | `HttpClient` + `SocketsHttpHandler` | Incluido |
| Control plane | Razor Pages | Incluido |
| Tests | xUnit + `WebApplicationFactory` | Última estable |
| Carga | k6 | Opcional |
| Topología | `docker-compose.yml` | Opcional en MVP |

Sin Entity Framework. Sin SQL Server. La configuración vive en `appsettings.json` y en memoria.

## 8. Convenciones

- **Idioma de código:** inglés.
- **Idioma de documentación:** español neutro.
- **Organización:** rebanadas verticales en `Features/`. Una carpeta por scope.
- **Dependencias:** el núcleo no referencia ASP.NET. No recibe `HttpContext`.
- **Commits:** `feat(scope-NN): descripción`.
- **Puertos:** proxy en `8080`. Upstreams en `5001`, `5002`, `5003`.
- **Upstreams:** el mismo proyecto `Upstream.Echo` en tres procesos. Cada proceso usa un puerto y un identificador distinto.
- **Rutas reservadas:** `/dashboard`. El proxy no la reenvía.
- **Configuración:** sección `Upstreams` en `appsettings.json`.

## 9. Glosario

- **Proxy reverso:** servidor que recibe requests y las reenvía a servidores internos.
- **Upstream:** servidor destino que recibe el tráfico reenviado.
- **Data plane:** camino que recorren los datos de una request.
- **Control plane:** camino que observa el sistema.
- **Hop-by-hop header:** header válido solo para un salto de red. No se reenvía.
- **Streaming:** transmitir bytes mientras llegan. Sin esperar el cuerpo completo.
- **Backpressure:** control de velocidad cuando el consumidor es más lento que el productor.
- **Round robin:** selección circular y ordenada de upstreams.
- **Health check:** consulta periódica para decidir si un upstream está sano.
- **Keep-alive:** reutilización de una conexión TCP para varias requests.
- **Idempotente:** operación que produce el mismo resultado si se repite.
- **MVP:** versión mínima que demuestra el valor del sistema.

## 10. Límites conocidos

- El dashboard comparte puerto con el proxy. Un upstream con ruta `/dashboard` queda inaccesible. Aceptable en el MVP.
- La configuración es de solo lectura. Se edita en `appsettings.json` y requiere reiniciar el proxy.
- Sin TLS. El tráfico es HTTP plano en localhost.
- Los contadores se pierden al reiniciar el proceso.
