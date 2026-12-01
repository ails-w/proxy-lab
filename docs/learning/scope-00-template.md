# Scope NN: [Nombre del Scope]

> Fecha: AAAA-MM-DD. Estado: cerrado.

## 1. Contrato del Scope

- **Criterio de done:** [Condición observable que define el cierre].
- **Evidencia de cierre:** [Comando que lo demuestra].

## 2. Qué se construyó

[Una oración. Voz activa. Sin adjetivos.]

## 3. Flujo Visual

```mermaid
sequenceDiagram
    participant C as Cliente
    participant P as ProxyEndpoint
    participant F as ProxyForwarder
    participant U as Upstream

    C->>P: Request
    P->>F: ProxyRequest
    F->>U: Request reenviada
    U-->>F: Response
    F-->>P: ProxyResponse
    P-->>C: Response
```

## 4. Decisiones Técnicas

| Decisión | Elegido | Descartado | Razón |
|---|---|---|---|
| [Punto de decisión] | [Opción A] | [Opción B] | [Motivo técnico concreto] |

## 5. Ejemplo Mínimo de Código

```csharp
// Pega aquí solo las 5 a 15 líneas más importantes del scope.
```

## 6. Conceptos Clave

- **[Término]:** [Definición literal en una oración corta. Sin sinónimos.]

## 7. Evidencia de Done

```text
$ [comando]
[salida relevante]
```

## 8. Trampa Real / Bug Resuelto

- **Error:** [Qué falló exactamente. Incluye el mensaje.]
- **Causa:** [Por qué ocurrió.]
- **Solución:** [Acción concreta que lo resolvió.]
- **Regla para el futuro:** [Qué harás distinto la próxima vez.]
