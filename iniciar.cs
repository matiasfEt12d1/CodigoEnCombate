// =====================================================================
// iniciar.cs
// Prepara la base de MySQL e inicia la API de Código en combate.
// Es una aplicación de un solo archivo: funciona igual en Windows y en
// Linux y solo necesita el SDK de .NET y el cliente mysql.
//
//   Con .NET 10:  dotnet iniciar.cs
//   Con .NET 8:   dotnet run --project iniciar   (usa iniciar/Iniciar.csproj)
//
// No lleva la línea #!/usr/bin/env dotnet porque con .NET 8 no compila.
//
// Las contraseñas se piden en cada ejecución y no se guardan en ningún
// archivo del repositorio: los scripts SQL se copian en memoria con los
// valores reemplazados y las cadenas de conexión se pasan a la API como
// variables de entorno solo para ese proceso.
// =====================================================================

using System.Data.Common;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

const string BaseOriginal = "combate_api";
const string Servidor = "localhost";

var utf8 = new UTF8Encoding(false);
Console.OutputEncoding = utf8;

string raiz = BuscarRaiz();
string proyectoApi = Path.Combine(raiz, "src", "API", "API.csproj");

Titulo("Código en combate - inicio de la API");
Console.WriteLine($"Repositorio: {raiz}");

string mysql = BuscarMysql();
Console.WriteLine($"Cliente mysql: {mysql}");

// ---------------------------------------------------------------------
// 1. Usuario de MySQL con permisos para crear bases y usuarios
// ---------------------------------------------------------------------
Titulo("Conexión a MySQL");
string usuarioMysql;
string claveMysql;
while (true)
{
    usuarioMysql = Preguntar("Usuario de MySQL", "root");
    claveMysql = PreguntarSecreto($"Contraseña de '{usuarioMysql}'");
    var prueba = EjecutarMysql(usuarioMysql, claveMysql, null, "SELECT 1;");
    if (prueba.Exito) { Ok("Conexión correcta."); break; }
    Error($"No se pudo conectar: {prueba.Errores.Trim()}");
}

// Permisos globales del usuario: sin ellos no se pueden crear los usuarios de la API
// ni los del simulador, y las variables se arman con el usuario con el que se ingresó.
var privilegios = LeerPrivilegiosGlobales();
bool puedeUsuariosApi = new[] { "CREATE USER", "RELOAD", "GRANT OPTION" }.All(privilegios.Contains);
// scripts/usuarios.sql otorga ALL PRIVILEGES ON *.* WITH GRANT OPTION: hay que tener
// todos los privilegios estáticos de MySQL 8.0 a nivel global.
string[] privilegiosEstaticos =
[
    "SELECT", "INSERT", "UPDATE", "DELETE", "CREATE", "DROP", "RELOAD", "SHUTDOWN", "PROCESS", "FILE",
    "REFERENCES", "INDEX", "ALTER", "SHOW DATABASES", "SUPER", "CREATE TEMPORARY TABLES", "LOCK TABLES",
    "EXECUTE", "REPLICATION SLAVE", "REPLICATION CLIENT", "CREATE VIEW", "SHOW VIEW", "CREATE ROUTINE",
    "ALTER ROUTINE", "CREATE USER", "EVENT", "TRIGGER", "CREATE TABLESPACE", "CREATE ROLE", "DROP ROLE",
];
bool puedeUsuariosSimulador = puedeUsuariosApi && privilegiosEstaticos.All(privilegios.Contains);
if (!puedeUsuariosApi)
    Aviso($"'{usuarioMysql}' no puede crear usuarios de MySQL: se omiten los scripts de usuarios.");
else if (!puedeUsuariosSimulador)
    Aviso($"'{usuarioMysql}' no tiene todos los permisos globales: se omite scripts/usuarios.sql.");

// ---------------------------------------------------------------------
// 2. Nombre de la base
// ---------------------------------------------------------------------
Titulo("Base de datos");
string baseDatos;
bool baseExiste;
while (true)
{
    baseDatos = Preguntar("Nombre de la base", BaseOriginal);
    if (!Regex.IsMatch(baseDatos, "^[A-Za-z0-9_]{1,64}$"))
    {
        Error("Usar solo letras, números y guiones bajos (máximo 64 caracteres).");
        continue;
    }

    // Se entra directo a la base: information_schema solo muestra las bases sobre
    // las que el usuario tiene permisos, así que no alcanza para saber si existe.
    var acceso = EjecutarMysql(usuarioMysql, claveMysql, baseDatos, "SELECT 1;");
    if (acceso.Exito) { baseExiste = true; break; }
    if (acceso.Errores.Contains("1049")) { baseExiste = false; break; } // Unknown database
    Error($"'{usuarioMysql}' no tiene permisos sobre la base '{baseDatos}'. Elegir otra.");
}

bool instalar;
if (baseExiste)
{
    Console.WriteLine($"La base '{baseDatos}' ya existe.");
    instalar = Confirmar("¿Recrearla desde cero? Se borran todos sus datos", false);
}
else
{
    Console.WriteLine($"La base '{baseDatos}' no existe: se va a crear con los scripts del repositorio.");
    instalar = true;
}

// Datos iniciales: los scripts con los datos de muestra o el backup (backup/combate_api.sql).
bool usarBackup = false;
if (instalar)
{
    Console.WriteLine("¿Con qué datos se carga la base?");
    Console.WriteLine("  1) Datos de muestra (sql/ y scripts/)");
    Console.WriteLine("  2) Backup (backup/combate_api.sql)");
    while (true)
    {
        string opcion = Preguntar("Opción", "1");
        if (opcion == "1") break;
        if (opcion == "2") { usarBackup = true; break; }
        Error("Elegir 1 o 2.");
    }
}

// ---------------------------------------------------------------------
// 3. Variables de entorno: primero las de la API y después las del simulador
// ---------------------------------------------------------------------
Titulo("Variables de entorno");

var api = new (string Variable, string Usuario, string Marcador)[]
{
    ("ConnectionStrings__ApiInvitado", "combate_invitado", "CAMBIAR_password_invitado"),
    ("ConnectionStrings__ApiAdministrador", "combate_admin", "CAMBIAR_password_admin"),
};
var simulador = new (string Variable, string Usuario, string Marcador)[]
{
    ("ConnectionStrings__Desarrollo", "desarrollador", "CAMBIAR_password_desarrollador"),
    ("ConnectionStrings__Administrador", "administrador", "CAMBIAR_password_administrador"),
};

// Variable de entorno -> usuario y contraseña con los que se arma la cadena de conexión.
var conexiones = new List<(string Variable, string Usuario, string Clave)>();
// Contraseñas de los usuarios que crean los scripts (reemplazan los CAMBIAR_...).
var claves = new Dictionary<string, string>();

Console.WriteLine();
bool crearUsuariosApi = false;
if (Confirmar("¿Exportar las variables de la API (ApiInvitado y ApiAdministrador)?", true))
    crearUsuariosApi = ConfigurarGrupo(api, puedeUsuariosApi);

Console.WriteLine();
bool crearUsuariosSimulador = false;
if (Confirmar("¿Exportar también las del simulador (Desarrollo y Administrador)?", false))
    crearUsuariosSimulador = ConfigurarGrupo(simulador, puedeUsuariosSimulador);

// Las variables que no se exportan acá las toma la API del entorno, si ya estaban definidas.
var faltantes = api.Concat(simulador)
    .Where(c => conexiones.All(x => x.Variable != c.Variable)
             && string.IsNullOrEmpty(Environment.GetEnvironmentVariable(c.Variable)))
    .Select(c => c.Variable)
    .ToList();
if (faltantes.Count > 0)
{
    Console.WriteLine();
    Aviso("Sin definir (las rutas que las usen van a fallar):");
    foreach (string v in faltantes) Aviso($"  {v}");
}

// Pide las contraseñas de un grupo de variables. Devuelve true si sus usuarios
// se crean con los scripts (base nueva y permisos suficientes).
bool ConfigurarGrupo((string Variable, string Usuario, string Marcador)[] grupo, bool puedeCrear)
{
    bool crear = instalar && puedeCrear;

    // Sin permisos para crear usuarios: se puede usar el mismo usuario del ingreso.
    if (!puedeCrear && Confirmar($"¿Usar '{usuarioMysql}' para estas variables?", true))
    {
        foreach (var c in grupo)
            conexiones.Add((c.Variable, usuarioMysql, claveMysql));
        if (grupo.Any(c => c.Variable == "ConnectionStrings__ApiInvitado"))
            Aviso($"ApiInvitado va a tener los mismos permisos que '{usuarioMysql}' (no solo lectura).");
        return false;
    }

    Console.WriteLine(crear
        ? "Los usuarios se crean con estas contraseñas."
        : "Ingresar las contraseñas que ya tienen los usuarios en MySQL.");
    foreach (var c in grupo)
    {
        while (true)
        {
            string clave = PreguntarSecreto($"Contraseña de '{c.Usuario}' ({c.Variable})");
            if (clave.Length == 0) { Error("La contraseña no puede estar vacía."); continue; }
            if (crear && PreguntarSecreto("Repetir la contraseña") != clave) { Error("No coinciden."); continue; }
            claves[c.Usuario] = clave;
            conexiones.Add((c.Variable, c.Usuario, clave));
            break;
        }
    }
    return crear;
}

// ---------------------------------------------------------------------
// 4. Scripts SQL (solo si hay que crear o recrear la base)
// ---------------------------------------------------------------------
if (instalar)
{
    Titulo($"Creando la base '{baseDatos}'");
    // El backup tiene estructura, datos y procedimientos, pero no usuarios:
    // después se ejecutan los dos scripts de usuarios, como indica el README.
    string[] scripts = usarBackup
        ?
        [
            "backup/combate_api.sql",
            "sql/02_usuarios.sql",
            "scripts/usuarios.sql",
        ]
        :
        [
            "sql/01_estructura.sql",
            "sql/02_usuarios.sql",
            "sql/03_datos_muestra.sql",
            "scripts/ddl.sql",
            "scripts/sp.sql",
            "scripts/estadisticas.sql",
            "scripts/usuarios.sql",
        ];

    foreach (string script in scripts)
    {
        // Los usuarios se crean solo si se exportan sus variables y si el usuario
        // del ingreso tiene permisos para crearlos.
        if ((script == "sql/02_usuarios.sql" && !crearUsuariosApi) || (script == "scripts/usuarios.sql" && !crearUsuariosSimulador))
        {
            Console.Write($"  {script,-30}");
            Console.WriteLine("omitido");
            continue;
        }

        string ruta = Path.Combine(raiz, script.Replace('/', Path.DirectorySeparatorChar));
        string sql = File.ReadAllText(ruta, Encoding.UTF8);

        sql = sql.Replace(BaseOriginal, baseDatos);
        foreach (var c in api.Concat(simulador))
            if (claves.TryGetValue(c.Usuario, out string? clave))
                sql = sql.Replace($"'{c.Marcador}'", $"'{EscaparSql(clave)}'");

        if (script == "backup/combate_api.sql")
        {
            // El backup crea la base con IF NOT EXISTS y no la borra: se borra antes
            // para que no queden tablas de una versión anterior.
            sql = $"DROP DATABASE IF EXISTS `{baseDatos}`;\n" + sql;
            // Los procedimientos se guardaron con DEFINER=`root`@`localhost`; se crean a nombre
            // del usuario que ejecuta el script, así funciona aunque no sea root.
            sql = Regex.Replace(sql, @"DEFINER=`[^`]*`@`[^`]*`", "DEFINER=CURRENT_USER");
        }

        // scripts/usuarios.sql usa CREATE USER IF NOT EXISTS: si el usuario ya existía,
        // se le asigna la contraseña nueva para que coincida con la variable de entorno.
        if (script == "scripts/usuarios.sql")
        {
            sql += $"\nALTER USER 'administrador'@'localhost' IDENTIFIED BY '{EscaparSql(claves["administrador"])}';"
                 + $"\nALTER USER 'desarrollador'@'localhost' IDENTIFIED BY '{EscaparSql(claves["desarrollador"])}';"
                 + "\nFLUSH PRIVILEGES;\n";
        }

        Console.Write($"  {script,-30}");
        var r = EjecutarMysql(usuarioMysql, claveMysql, null, sql);
        if (!r.Exito)
        {
            Console.WriteLine();
            Error(r.Errores.Trim());
            Salir(1);
        }
        Ok("listo");
    }
}

// ---------------------------------------------------------------------
// 5. Verificar que cada usuario de la API pueda entrar a la base
// ---------------------------------------------------------------------
if (conexiones.Count > 0) Titulo("Verificando los usuarios");
bool todosOk = true;
foreach (var c in conexiones.DistinctBy(x => x.Usuario))
{
    Console.Write($"  {c.Usuario,-18}");
    var r = EjecutarMysql(c.Usuario, c.Clave, baseDatos, "SELECT 1;");
    if (r.Exito) Ok("conecta");
    else { todosOk = false; Error(r.Errores.Trim()); }
}
if (!todosOk && !Confirmar("Hay usuarios que no pueden conectarse. ¿Iniciar la API igual?", false))
    Salir(1);

// ---------------------------------------------------------------------
// 6. Iniciar la API con las variables de entorno
// ---------------------------------------------------------------------
Titulo("Iniciando la API");
Console.WriteLine("Swagger: http://localhost:5080/swagger");
Console.WriteLine("Para detenerla: Ctrl+C");
Console.WriteLine();

var inicio = new ProcessStartInfo("dotnet") { UseShellExecute = false, WorkingDirectory = raiz };
inicio.ArgumentList.Add("run");
inicio.ArgumentList.Add("--project");
inicio.ArgumentList.Add(proyectoApi);
foreach (var c in conexiones)
    inicio.Environment[c.Variable] = CadenaConexion(baseDatos, c.Usuario, c.Clave);

// Ctrl+C lo recibe también la API; este proceso solo espera a que termine.
Console.CancelKeyPress += (_, e) => e.Cancel = true;
using (var procesoApi = Process.Start(inicio)!)
{
    procesoApi.WaitForExit();
    Salir(procesoApi.ExitCode);
}

// =====================================================================
// Funciones auxiliares
// =====================================================================

string BuscarRaiz()
{
    var candidatos = new List<string?>
    {
        AppContext.GetData("EntryPointFileDirectoryPath") as string,
        Directory.GetCurrentDirectory(),
    };
    foreach (string? inicioBusqueda in candidatos)
    {
        for (var dir = inicioBusqueda is null ? null : new DirectoryInfo(inicioBusqueda); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "src", "API", "API.csproj")))
                return dir.FullName;
    }
    Error("No se encontró src/API/API.csproj. Ejecutar el script desde la carpeta del repositorio.");
    Salir(1);
    return "";
}

string BuscarMysql()
{
    string ejecutable = OperatingSystem.IsWindows() ? "mysql.exe" : "mysql";
    foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
    {
        if (dir.Length == 0) continue;
        string ruta = Path.Combine(dir.Trim('"'), ejecutable);
        if (File.Exists(ruta)) return ruta;
    }

    if (OperatingSystem.IsWindows())
    {
        foreach (string programas in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                                             Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
        {
            string carpeta = Path.Combine(programas, "MySQL");
            if (programas.Length == 0 || !Directory.Exists(carpeta)) continue;
            var encontrado = Directory.GetDirectories(carpeta)
                .OrderByDescending(d => d)
                .Select(d => Path.Combine(d, "bin", ejecutable))
                .FirstOrDefault(File.Exists);
            if (encontrado != null) return encontrado;
        }
    }

    Console.WriteLine("No se encontró el cliente mysql en el PATH.");
    while (true)
    {
        string ruta = Preguntar($"Ruta completa de {ejecutable}", "");
        if (File.Exists(ruta)) return ruta;
        Error("El archivo no existe.");
    }
}

// Ejecuta SQL con el cliente mysql. La contraseña va en un archivo de opciones
// temporal (no en la línea de comandos, donde la verían otros procesos) que se borra al terminar.
(bool Exito, string Salida, string Errores) EjecutarMysql(string usuario, string clave, string? baseDatosUso, string sql, params string[] extras)
{
    string opciones = Path.Combine(Path.GetTempPath(), $"combate_{Guid.NewGuid():N}.cnf");
    try
    {
        File.WriteAllText(opciones,
            $"[client]\nuser=\"{EscaparOpcion(usuario)}\"\npassword=\"{EscaparOpcion(clave)}\"\nhost={Servidor}\n", utf8);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(opciones, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        var psi = new ProcessStartInfo(mysql)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = utf8,
            StandardOutputEncoding = utf8,
            StandardErrorEncoding = utf8,
            WorkingDirectory = raiz,
        };
        psi.ArgumentList.Add($"--defaults-extra-file={opciones}");
        psi.ArgumentList.Add("--default-character-set=utf8mb4");
        foreach (string e in extras) psi.ArgumentList.Add(e);
        if (baseDatosUso != null) psi.ArgumentList.Add(baseDatosUso);

        using var proceso = Process.Start(psi)!;
        var salida = proceso.StandardOutput.ReadToEndAsync();
        var errores = proceso.StandardError.ReadToEndAsync();
        proceso.StandardInput.Write(sql);
        proceso.StandardInput.Close();
        proceso.WaitForExit();

        // El cliente avisa en stderr cuando se usa un archivo de opciones; no es un error.
        string err = string.Join('\n', errores.Result.Split('\n')
            .Where(l => !l.Contains("[Warning]", StringComparison.OrdinalIgnoreCase) && l.Trim().Length > 0));
        return (proceso.ExitCode == 0, salida.Result, err);
    }
    finally
    {
        try { File.Delete(opciones); } catch { }
    }
}

// Privilegios globales (ON *.*) del usuario conectado. GRANT OPTION no figura como
// privilegio propio sino como IS_GRANTABLE = 'YES' en cada fila.
HashSet<string> LeerPrivilegiosGlobales()
{
    const string consulta =
        "SELECT PRIVILEGE_TYPE, IS_GRANTABLE FROM information_schema.USER_PRIVILEGES " +
        "WHERE GRANTEE = CONCAT('''', SUBSTRING_INDEX(CURRENT_USER(), '@', 1), '''@''', " +
        "SUBSTRING_INDEX(CURRENT_USER(), '@', -1), '''');";
    var r = EjecutarMysql(usuarioMysql, claveMysql, null, consulta, "-N", "-B");
    var resultado = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (string linea in r.Salida.Split('\n', StringSplitOptions.RemoveEmptyEntries))
    {
        string[] partes = linea.TrimEnd('\r').Split('\t');
        resultado.Add(partes[0]);
        if (partes.Length > 1 && partes[1] == "YES") resultado.Add("GRANT OPTION");
    }
    return resultado;
}

string CadenaConexion(string db, string usuario, string clave)
{
    // DbConnectionStringBuilder pone comillas si la contraseña tiene ';', '=' o comillas.
    var b = new DbConnectionStringBuilder
    {
        ["Server"] = Servidor,
        ["Database"] = db,
        ["Uid"] = usuario,
        ["Pwd"] = clave,
    };
    return b.ConnectionString;
}

static string EscaparSql(string valor) => valor.Replace("\\", "\\\\").Replace("'", "''");

static string EscaparOpcion(string valor) => valor.Replace("\\", "\\\\").Replace("\"", "\\\"");

static string Preguntar(string texto, string defecto)
{
    Console.Write(defecto.Length > 0 ? $"{texto} [{defecto}]: " : $"{texto}: ");
    string? linea = Console.ReadLine();
    if (linea == null) { Console.WriteLine(); Environment.Exit(1); }
    linea = linea.Trim().Trim('﻿');
    return linea.Length == 0 ? defecto : linea;
}

static bool Confirmar(string texto, bool defecto)
{
    while (true)
    {
        string r = Preguntar($"{texto} ({(defecto ? "S/n" : "s/N")})", "").ToLowerInvariant();
        if (r.Length == 0) return defecto;
        if (r is "s" or "si" or "sí" or "y" or "yes") return true;
        if (r is "n" or "no") return false;
    }
}

// Lee una contraseña sin mostrarla (muestra '*' por cada carácter).
static string PreguntarSecreto(string texto)
{
    Console.Write($"{texto}: ");
    if (Console.IsInputRedirected)
    {
        string? linea = Console.ReadLine();
        if (linea == null) { Console.WriteLine(); Environment.Exit(1); }
        Console.WriteLine();
        return linea;
    }

    var clave = new StringBuilder();
    while (true)
    {
        var tecla = Console.ReadKey(intercept: true);
        if (tecla.Key == ConsoleKey.Enter) break;
        if (tecla.Key == ConsoleKey.Backspace)
        {
            if (clave.Length > 0) { clave.Length--; Console.Write("\b \b"); }
        }
        else if (!char.IsControl(tecla.KeyChar))
        {
            clave.Append(tecla.KeyChar);
            Console.Write('*');
        }
    }
    Console.WriteLine();
    return clave.ToString();
}

static void Titulo(string texto)
{
    Console.WriteLine();
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine($"== {texto} ==");
    Console.ResetColor();
}

static void Ok(string texto)
{
    Console.ForegroundColor = ConsoleColor.Green;
    Console.WriteLine(texto);
    Console.ResetColor();
}

static void Aviso(string texto)
{
    Console.ForegroundColor = ConsoleColor.Yellow;
    Console.WriteLine(texto);
    Console.ResetColor();
}

static void Error(string texto)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine(texto);
    Console.ResetColor();
}

static void Salir(int codigo)
{
    if (!Console.IsInputRedirected)
    {
        Console.WriteLine("Presionar Enter para cerrar...");
        Console.ReadLine();
    }
    Environment.Exit(codigo);
}
