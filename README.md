<h1 align="center">E.T. Nº12 D.E. 1º "Libertador Gral. José de San Martín"</h1>

<p align="center">
  <img src="https://et12.edu.ar/imgs/et12.svg" alt="ET12 Logo" width="240">
</p>

# Código en combate

Simulador de batallas por turnos desarrollado en **.NET 10 con C#**, aplicando arquitectura por capas, principios de Programación Orientada a Objetos (Herencia, Polimorfismo, Encapsulamiento) y persistencia en **MySQL** utilizando **Dapper** y **MySqlConnector**. Incluye una Web API con Minimal API y Swagger para administrar personajes, combates y turnos.

Hecho mediante los planes de aprendizaje nivel 2 *Código en combate* (Software 2.3, 3er bimestre) y *Combate por API* (Software 2.4, 4to bimestre), de la especialidad "Computación", cursando 5to año en una escuela técnica de la Ciudad Autónoma de Buenos Aires, Argentina.

![C#](https://img.shields.io/badge/Language-C%23-blue)
![.NET](https://img.shields.io/badge/Framework-.NET%2010.0-purple)
![MySQL](https://img.shields.io/badge/Database-MySQL%208.0-violet)
![Minimal API](https://img.shields.io/badge/Web%20API-Minimal%20API-blue)
![Swagger](https://img.shields.io/badge/Docs-Swagger-green)
![Dapper](https://img.shields.io/badge/ORM-Dapper-orange)
![xUnit](https://img.shields.io/badge/Tests-xUnit-red)

---

## Estructura

```text
CodigoEnCombate/
├── backup/combate_api.sql   Backup de la base combate_api (API y simulador)
├── docs/
│   ├── punto-de-partida.md  Modelo inicial y dudas, antes de programar
│   ├── indagacion.md        Pruebas de concepto y corrección de las hipótesis iniciales
│   ├── reflexion-final.md   Comparación entre el modelo inicial y el proyecto terminado
│   └── matrizPermisos.md    Permisos de los usuarios de la API y del simulador
├── exploracion/             Pruebas de concepto de la indagación (Minimal API, DTO, dependencias y Swagger)
├── scripts/                 Tablas, procedimientos y usuarios del simulador (en combate_api)
├── sql/                     Base combate_api: estructura, usuarios de la API y datos de muestra
├── iniciar/Iniciar.csproj   Proyecto para ejecutar iniciar.cs con .NET 8
├── iniciar.cs               Prepara la base e inicia la API (ver "Inicio rápido")
└── src/
    ├── API/                 Programa principal: rutas, Swagger e inyección de dependencias
    ├── Aplicacion/          Servicios, interfaces y DTO
    ├── Persistencia/        Dominio, conexiones y repositorios
    ├── Tests/               Pruebas con xUnit (sin MySQL)
    └── Proyecto.sln
```

Dependencias: `API -> Aplicacion, Persistencia`, `Aplicacion -> Persistencia` y `Tests -> Aplicacion, Persistencia`.

---

## Instalación

Requisitos: **.NET SDK 10.0** (o 8.0, ver [En una PC con solo .NET 8](#en-una-pc-con-solo-net-8)) y **MySQL 8.0**.

```bash
git clone https://github.com/matiasfEt12d1/CodigoEnCombate.git
cd CodigoEnCombate
dotnet restore src/Proyecto.sln
```

---

## Inicio rápido con `iniciar.cs`

`iniciar.cs` es una aplicación de un solo archivo que hace todo el proceso de las secciones siguientes en un paso: prepara la base y arranca la API. Se ejecuta desde la raíz del repositorio, en Windows y en Linux:

```bash
dotnet iniciar.cs                # con el SDK 10
dotnet run --project iniciar     # con el SDK 8 (también funciona con el 10)
```

**Requisitos**: .NET SDK 10.0 u 8.0, un servidor MySQL 8.0 en `localhost`, el cliente `mysql` (lo busca en el `PATH` y, en Windows, en `Program Files\MySQL`; si no lo encuentra, pide la ruta) y un usuario de MySQL que pueda crear bases y usuarios (por ejemplo `root`).

**Qué hace**:

1. Pide el usuario y la contraseña de MySQL y prueba la conexión.
2. Pide el nombre de la base (por defecto `combate_api`). Si ya existe, pregunta si se recrea desde cero; si no, la crea.
3. Si hay que crearla, pregunta con qué datos: los de muestra (`sql/01`, `02` y `03`, y después `scripts/ddl.sql`, `sp.sql`, `estadisticas.sql` y `usuarios.sql`) o el backup (`backup/combate_api.sql` y después los dos scripts de usuarios).
4. Pregunta si se exportan las variables de la API (`ApiInvitado` y `ApiAdministrador`) y las del simulador (`Desarrollo` y `Administrador`), y pide la contraseña de cada usuario. Los scripts de usuarios de un grupo que no se exporta no se ejecutan.
5. Verifica que cada usuario pueda conectarse a la base.
6. Inicia la API con `dotnet run` y las cadenas de conexión como variables de entorno. Swagger queda en `http://localhost:5080/swagger`; se detiene con `Ctrl+C`.

**No guarda contraseñas**: se piden en cada ejecución y no se escriben en ningún archivo del repositorio. Los scripts SQL se copian en memoria con los valores `CAMBIAR_...` reemplazados, las cadenas de conexión existen solo para el proceso de la API, y la contraseña de cada llamada a `mysql` va en un archivo de opciones temporal que se borra al terminar.

---

## Base de datos `combate_api`

La API y el simulador del bimestre anterior comparten una sola base, `combate_api`, y la misma tabla `personajes`. El simulador agrega sus tablas (`Habilidades`, `Batallas` e `HistorialBatallas`) y sus stored procedures sobre ella.

**La API funciona solo con `sql/01_estructura.sql`, `sql/02_usuarios.sql` y `sql/03_datos_muestra.sql`.** `scripts/install.sql` es opcional: solo hace falta para el simulador. Como `01_estructura.sql` borra la base, si se usa el simulador hay que volver a ejecutar `scripts/install.sql` después.

Los scripts usan contraseñas de ejemplo. **Antes de ejecutarlos**, reemplazar los valores `CAMBIAR_...` en `sql/02_usuarios.sql` y `scripts/usuarios.sql`, y no subir las contraseñas reales al repositorio. Todos los comandos se ejecutan desde la raíz del repositorio, en este orden:

```bash
mysql -u root -p -e "source sql/01_estructura.sql"
mysql -u root -p -e "source sql/02_usuarios.sql"
mysql -u root -p -e "source sql/03_datos_muestra.sql"
mysql -u root -p -e "source scripts/install.sql"   # opcional: solo para el simulador
```

1. **Estructura**: crea la base con las tablas `personajes`, `combates` y `turnos`. Borra la base si ya existía (también las tablas del simulador), así que después hay que volver a ejecutar el paso 4 si se usa el simulador.
2. **Usuarios de la API**: `combate_admin` con todos los permisos sobre la base y `combate_invitado` con solo `SELECT`.
3. **Datos de muestra**: 5 personajes, 3 combates y 13 turnos.
4. **Simulador** (opcional): ejecuta en orden `ddl` (tablas), `sp` (procedimientos de batalla), `estadisticas` (procedimientos de reportes) y `usuarios` (`administrador` con todos los permisos del servidor y `desarrollador` con todos los permisos sobre `combate_api`). Cada uno también puede ejecutarse solo, por ejemplo `mysql -u root -p -e "source scripts/sp.sql"`.

La comparación entre el usuario que juega y el administrador del simulador está en [`docs/matrizPermisos.md`](docs/matrizPermisos.md).

**Backup** (estructura, datos y stored procedures, sin usuarios ni contraseñas). El plan nombra el archivo de dos formas: `backup/backup.sql` en el árbol de carpetas y `backup/combate_api.sql` en el entregable; se usó el nombre del entregable. Como la API y el simulador comparten la base, el dump incluye también las tablas y los procedimientos del simulador.

```bash
mysqldump -u root -p --databases combate_api --routines --single-transaction --skip-dump-date --set-gtid-purged=OFF --result-file=backup/combate_api.sql
```

**Restaurar** (en un servidor nuevo, ejecutar después `sql/02_usuarios.sql` y `scripts/usuarios.sql`):

```bash
mysql -u root -p -e "source backup/combate_api.sql"
```

**Permisos del invitado**: el primer comando lista los personajes; los otros dos fallan con `ERROR 1142 ... command denied` y no cambian nada.

```bash
mysql -u combate_invitado -p combate_api -e "SELECT id, nombre FROM personajes;"
mysql -u combate_invitado -p combate_api -e "INSERT INTO personajes (nombre, tipo, vida_max, ataque, defensa) VALUES ('Intruso', 'Guerrero', 100, 10, 5);"
mysql -u combate_invitado -p combate_api -e "UPDATE turnos SET nota = 'cambio' WHERE id = 1;"
```

---

## Variables de entorno

Las contraseñas no se guardan en el repositorio: cada conexión se define con una variable de entorno. **Para la API alcanzan `ConnectionStrings__ApiInvitado` y `ConnectionStrings__ApiAdministrador`**; `ConnectionStrings__Desarrollo` y `ConnectionStrings__Administrador` solo hacen falta para el simulador.

| Variable | Base | Usuario | Uso |
| :--- | :--- | :--- | :--- |
| `ConnectionStrings__ApiInvitado` | `combate_api` | `combate_invitado` | Consultas `GET` de la API |
| `ConnectionStrings__ApiAdministrador` | `combate_api` | `combate_admin` | Escrituras de la API |
| `ConnectionStrings__Desarrollo` | `combate_api` | `desarrollador` | Servicios del simulador |
| `ConnectionStrings__Administrador` | `combate_api` | `administrador` | Tareas con privilegios globales |

Ejemplo en PowerShell (en Bash: `export NOMBRE="valor"`):

```powershell
$env:ConnectionStrings__ApiInvitado = "Server=localhost;Database=combate_api;Uid=combate_invitado;Pwd=TU_PASSWORD;"
$env:ConnectionStrings__ApiAdministrador = "Server=localhost;Database=combate_api;Uid=combate_admin;Pwd=TU_PASSWORD;"
$env:ConnectionStrings__Desarrollo = "Server=localhost;Database=combate_api;Uid=desarrollador;Pwd=TU_PASSWORD;"
$env:ConnectionStrings__Administrador = "Server=localhost;Database=combate_api;Uid=administrador;Pwd=TU_PASSWORD;"
```

---

## Compilar, probar e iniciar

```bash
dotnet build src/Proyecto.sln
dotnet test src/Proyecto.sln
dotnet run --project src/API/API.csproj
```

Las pruebas no necesitan MySQL. La API queda en `http://localhost:5080` y Swagger en **`http://localhost:5080/swagger`**.

### En una PC con solo .NET 8

No hay que cambiar nada: los proyectos de `src` compilan para .NET 10 con el SDK 10 y para .NET 8 con el SDK 8 (lo elige la segunda línea `<TargetFramework>` de cada `.csproj`). Los comandos de arriba son los mismos, y `iniciar.cs` se ejecuta con `dotnet run --project iniciar`. Los proyectos de `exploracion` necesitan .NET 10.

---

## Ejemplos de las quince rutas

En orden, con los datos de muestra recién cargados. En Swagger: **Try it out**, completar y **Execute**.

| # | Solicitud | Cuerpo | Respuesta |
| :---: | :--- | :--- | :--- |
| 1 | `GET /api/personajes` | | `200`: los 5 personajes |
| 2 | `GET /api/personajes/1` | | `200`: Thorin |
| 3 | `GET /api/personajes/1/combates` | | `200`: el combate 1 (`[]` con el personaje 5) |
| 4 | `POST /api/personajes` | `{ "nombre": "Aragorn", "tipo": "Guerrero" }` | `201`: personaje con `id` 6 |
| 5 | `PUT /api/personajes/6` | `{ "nombre": "Aragorn II" }` | `200`: nombre actualizado |
| 6 | `DELETE /api/personajes/6` | | `204` |
| 7 | `GET /api/combates` | | `200`: los 3 combates |
| 8 | `POST /api/combates` | `{ "personaje1Id": 4, "personaje2Id": 5 }` | `201`: combate con `id` 4 |
| 9 | `GET /api/combates/4` | | `200`: participantes y `turnos: []` |
| 10 | `PUT /api/combates/4` | `{ "personaje1Id": 5, "personaje2Id": 1 }` | `200`: participantes nuevos |
| 11 | `DELETE /api/combates/4` | | `204` |
| 12 | `GET /api/combates/2/turnos` | | `200`: 2 turnos en orden |
| 13 | `POST /api/combates/2/turnos` | `{ "atacanteId": 3, "accion": "habilidad" }` | `200`: turno `id` 14 con `danio: 24` y estado del combate |
| 14 | `PUT /api/combates/2/turnos/14` | `{ "nota": "Disparo doble" }` | `200`: nota nueva, sigue `danio: 24` |
| 15 | `DELETE /api/combates/2/turnos/14` | | `204` |

Después del paso 14, `GET /api/combates/2` muestra lo mismo que después del 13: la nota no altera el daño. Después del 15, vuelve al estado previo: Legolia con 55 de vida y 10 flechas, Sombra con 61 y el turno de Legolia.

**Respuestas de `POST /api/combates/{id}/turnos`**: si el `atacanteId` no participa en el combate, la respuesta es `404`, porque para ese combate el atacante no existe. Ese `404` tiene prioridad sobre el `400` por atacar fuera de turno o en un combate finalizado (una `accion` inválida se valida antes y sigue dando `400`).

### Casos 409

| Solicitud | Motivo |
| :--- | :--- |
| `DELETE /api/personajes/1` | Thorin participó en un combate |
| `PUT /api/combates/1` con `{ "personaje1Id": 4, "personaje2Id": 5 }` | El combate ya tiene turnos |
| `DELETE /api/combates/1` | El combate ya tiene turnos |
| `DELETE /api/combates/1/turnos/1` | El turno no es el último |

Todos responden `409` con `{ "mensaje": "..." }` y un `GET` posterior muestra que no cambió nada.
