# ProxyLab

Proxy reverso y balanceador de carga didáctico. Recibe tráfico HTTP, elige un upstream y reenvía la request.

El proyecto enseña redes y backend .NET. Prioriza entender el camino crítico de una request sobre competir con Nginx.

## Estado

MVP en diseño. Scope 00 completado. Scope 01 en curso.

## Stack

- .NET 10
- ASP.NET Core + Razor Pages
- `HttpClient` con streaming
- xUnit

## Documentación

| Documento | Contenido |
|---|---|
| [docs/PROJECT.md](docs/PROJECT.md) | Qué es el sistema, arquitectura e invariantes |
| [docs/STATUS.md](docs/STATUS.md) | Scope activo y mapa de scopes |
| [AGENTS.md](AGENTS.md) | Reglas de trabajo |
| [docs/learning/](docs/learning/) | Notas de aprendizaje por scope |

## Arranque rápido

```bash
dotnet build
dotnet test
dotnet run --project src/Proxy
curl -v http://localhost:8080/
```

Los comandos funcionan a partir del Scope 01.

## Estructura

```
proxy-lab/
├── AGENTS.md
├── README.md
├── docs/
├── src/
│   ├── Proxy/
│   └── Upstream.Echo/
└── tests/
    └── Proxy.Tests/
```
