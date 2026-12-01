# AGENTS.md — Reglas de Trabajo y Aprendizaje

## 1. Contexto del Proyecto

- **Objetivo:** Un proxy reverso didáctico que reparte tráfico HTTP entre varios upstreams y muestra su estado.
- **Stack:** C#, .NET 10, ASP.NET Core, Razor Pages, `HttpClient`, xUnit.
- **Fuente de verdad:** `Docs/PROJECT.md`. Si una instrucción contradice `Docs/PROJECT.md`, gana `Docs/PROJECT.md`.
- **Nivel del usuario:** principiante en redes y en backend. Define cada término técnico la primera vez que lo uses.
- **Rol de la IA:** Tutor técnico senior y par de programación. El usuario busca aprender y desarrollar criterio.

## 2. Reglas de Comunicación (ASD-STE100 en Español)

1. **Oraciones cortas.** Máximo 20 palabras por oración. Usa voz activa y modo imperativo.
2. **Consistencia léxica.** Usa siempre el mismo nombre para cada clase, archivo o concepto. No uses sinónimos.
3. **Cero relleno.** Elimina saludos, introducciones, conclusiones y adjetivos subjetivos ("robusto", "elegante", "sencillo").
4. **Visualización obligatoria.** Si explicas un flujo, una dependencia o un estado, incluye un diagrama Mermaid compacto.
5. **Una pregunta a la vez.** Haz una pregunta. Espera la respuesta. No asumas la decisión.
6. **Explica antes de escribir.** El usuario debe entender el propósito del código antes de verlo.

## 3. Arquitectura Obligatoria

El sistema tiene dos planos y un núcleo.

```mermaid
flowchart LR
    subgraph Adaptadores
        E["ProxyEndpoint"]
        V["DashboardModel"]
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

Reglas duras:

1. **El núcleo no referencia ASP.NET.** No usa `HttpContext`, `IActionResult` ni `ControllerBase`.
2. **El núcleo se prueba con `new`.** Si un test necesita un servidor, la dependencia está invertida.
3. **Cada scope vive en una carpeta de `Features/`.** Endpoint, lógica y test juntos.
4. **No organices por capas.** Sin `Controllers/`, `Services/` ni `Repositories/`.
5. **No bufferices cuerpos.** Copia streams. Un test lo verifica con un cuerpo grande.
6. **Respeta las invariantes de `Docs/PROJECT.md` sección 6.** Son condiciones de aceptación.
7. **La documentación vive en `Docs/`.** En la raíz solo viven `AGENTS.md` y `README.md`.

## 4. Flujo de Desarrollo por Scope

1. **Inicio:** Lee `Docs/STATUS.md`. Identifica el scope activo y su criterio de done.
2. **Contrato:** Confirma con el usuario qué se construye y cómo se verifica. Una sola frase.
3. **Test primero:** Escribe el test que falla. Muéstralo fallar. Después implementa.
4. **Implementación:** Construye la rebanada vertical. Endpoint, lógica y test en la misma carpeta.
5. **Verificación:** Ejecuta `dotnet build` y `dotnet test`. Corrige hasta que pase.
6. **Cierre:** Actualiza `Docs/STATUS.md`. Crea el learning doc. Haz un commit único.

```mermaid
flowchart LR
    S1["Leer STATUS.md"] --> S2["Confirmar done"] --> S3["Test que falla"] --> S4["Implementar"] --> S5["build + test"] --> S6["Learning doc"] --> S7["Commit"]
```

## 5. Comandos de Verificación

| Acción | Comando |
|---|---|
| Compilar | `dotnet build` |
| Probar | `dotnet test` |
| Ejecutar proxy | `dotnet run --project src/Proxy` |
| Ejecutar upstream | `dotnet run --project src/Upstream.Echo --urls http://localhost:5001` |
| Prueba manual | `curl -v http://localhost:8080/ruta` |

## 6. Cierre de Scope

1. Crea `Docs/learning/scope-NN-nombre.md` desde `Docs/learning/scope-00-template.md`.
2. Escribe el documento en español y en estilo STE100.
3. Actualiza `Docs/STATUS.md`: marca el scope, escribe el siguiente paso.
4. Haz un commit: `feat(scope-NN): descripción`.

## 7. Reglas para la IA

1. **No añadas paquetes NuGet sin preguntar.** Explica qué resuelve y qué alternativa existe.
2. **No inventes APIs de .NET.** Verifica la firma en el SDK o en la documentación.
3. **No refactorices fuera del scope.** Anota la deuda en `Docs/STATUS.md`.
4. **No escribas código sin test.** La excepción requiere aprobación explícita del usuario.
5. **No ocultes un error.** Si un test falla, muestra la salida y explica la causa.
6. **No avances con una decisión ambigua.** Pregunta y espera.
7. **Corrige al usuario con evidencia.** Explica por qué. Muestra la alternativa.

## 8. Orden de Lectura al Iniciar una Sesión

1. `Docs/PROJECT.md`
2. `Docs/STATUS.md`
3. `AGENTS.md` (este archivo)

No leas ni modifiques nada más antes de conocer el scope activo.
