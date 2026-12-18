# 🍕 FARINA · Sistema de pedidos para pizzería

Proyecto del curso **Construcción y Prueba de Software (2026-II)**: una página web para hacer pedidos y gestionar el local.
Hecho en .NET 10 (C#), con pruebas en xUnit + Moq, cobertura con Coverlet/ReportGenerator y CI en GitHub Actions.

## Módulos

| Módulo | Qué hace | Archivo principal |
|---|---|---|
| 1. Autenticación | Login, registro de clientes, bloqueo tras 3 intentos fallidos, contraseñas con hash | `src/Pizzeria.Core/Autenticacion/ServicioAutenticacion.cs` |
| 2. Pedidos (módulo central) | Crear pedido, delivery o recojo, cancelar, historial del cliente (listado) y reporte del día (admin) | `src/Pizzeria.Core/Pedidos/ServicioPedidos.cs` |

### Reglas de negocio (de aquí salen los casos de prueba)

**Autenticación**
- Usuario y contraseña son obligatorios.
- 3 intentos fallidos seguidos bloquean la cuenta; un login correcto reinicia el contador.
- Usuario nuevo: de 4 a 15 caracteres, solo letras y números, que no esté repetido.
- Contraseña nueva: de 8 a 20 caracteres, con al menos 1 mayúscula y 1 número.

**Pedidos**
- Horario de atención: de 12:00 a 22:59.
- Entre 1 y 20 pizzas por pedido; cada pizza debe existir en el menú.
- Delivery exige dirección. Cuesta S/ 5.00, y es gratis si el subtotal es de S/ 60.00 o más.
- Si falla la notificación al cliente, el pedido igual queda registrado.
- Solo se puede cancelar un pedido propio que esté en estado *Registrado*.

## Estructura

```
PizzeriaSistema.slnx
src/Pizzeria.Core     → lógica de negocio (los 2 módulos), sin dependencias externas
src/Pizzeria.Web      → página web + API (ASP.NET Core minimal API)
tests/Pizzeria.Tests             → 84 pruebas unitarias (xUnit + Moq)
tests/Pizzeria.Tests.Integracion → 18 pruebas de la API completa (WebApplicationFactory)
pruebas-rendimiento/             → plan de JMeter (carga y estrés) y resultados
.github/workflows/ci.yml → pipeline: compila, prueba, mide cobertura (umbral 80 %) y escanea con OWASP ZAP
scripts/ci-local.ps1  → corre el mismo pipeline en tu PC
docs/                 → informe, diapositivas, guía de exposición, ficha de métricas y evidencias
```

## Cómo ejecutarlo

```powershell
dotnet run --project src/Pizzeria.Web --urls http://localhost:5080
```

Abre http://localhost:5080. Usuarios de prueba: `cliente / Farina2026` y `admin / Admin123` (el admin ve el reporte del día).

> `Pizzeria:ModoDemo` (en `appsettings.json`) hace que la web use siempre las 19:00 como hora, para poder hacer la demo en clase aunque sea fuera del horario de atención. Las pruebas usan un `IReloj` simulado con Moq.

## Cómo correr las pruebas

```powershell
dotnet test
```

O el pipeline completo con cobertura (lo mismo que hace GitHub Actions):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\ci-local.ps1
```

El reporte HTML queda en `coveragereport/index.html`.

Pruebas de mutación (miden si las pruebas detectan errores, no solo qué líneas ejecutan):

```powershell
dotnet tool install -g dotnet-stryker
cd tests/Pizzeria.Tests
dotnet stryker --project Pizzeria.Core.csproj
```

Resultados actuales: **102 pruebas en verde · 97,3 % líneas · 96,9 % ramas · 96,71 % de mutantes detectados**.

## Técnicas de prueba aplicadas

- **Partición de equivalencia y valores límite:** contraseña (7/8/20/21 caracteres), usuario (3/4/15/16), cantidad de pizzas (0/1/20/21), horario (11:59/12:00/22:59/23:00).
- **Tabla de decisión:** costo de delivery según tipo de entrega × subtotal ≥ S/ 60.
- **Arrange-Act-Assert** en todas las pruebas.
- **Moq:** `IRepositorioUsuarios`, `IRepositorioPedidos`, `INotificador` e `IReloj` con `Setup` y `Verify`.
- **Stub, mock y fake:**
  - *Stub:* un notificador que siempre devuelve `false`, para simular que falla.
  - *Mock:* `Verify(r => r.Guardar(...), Times.Once)`.
  - *Fake:* `RepositorioPedidosEnMemoria`, y un reloj fijo inyectado en las pruebas de integración.
- **Pruebas de integración de la API:** 401/403, IDOR, cookie HttpOnly/SameSite, cabeceras de seguridad, enumeración de usuarios.
- **TDD:** 3 ciclos con un commit por paso (rojo, verde, refactor).
- **Rendimiento:** JMeter, carga (50 usuarios) y estrés (hasta 1.600).
- **Seguridad:** OWASP ZAP (3 escaneos locales + baseline en el pipeline).
- **Mutación:** Stryker.NET, 85,45 % → 96,71 %.
- **Usabilidad:** 10 heurísticas de Nielsen, recorrido cognitivo, A/B testing, SUS/CSAT/NPS.

## Subir a GitHub (para que corra el pipeline)

1. Crea un repositorio vacío en GitHub, sin README.
2. En esta carpeta ejecuta:

```powershell
git add .
git commit -m "Proyecto pizzería: módulos de autenticación y pedidos con pruebas y CI"
git remote add origin https://github.com/TU_USUARIO/TU_REPO.git
git push -u origin main
```

3. En la pestaña **Actions** verás la ejecución. La cobertura aparece en el *Summary* y el reporte HTML en el artefacto `reporte-cobertura`.
