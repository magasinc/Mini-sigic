using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public class IncidenciasTests : IDisposable
{
    private readonly string ruta = Path.Combine(Path.GetTempPath(), $"sigic-test-{Guid.NewGuid()}.db");
    private readonly WebApplicationFactory<Program> api = new();
    private readonly WebApplicationFactory<Program> servidor;
    private readonly HttpClient cliente;

    public IncidenciasTests()
    {
        var conexion = new SqliteConnectionStringBuilder
        {
            DataSource = ruta,
            Pooling = false
        }.ToString();

        servidor = api.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Sigic"] = conexion
                })));

        
        cliente = servidor.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        using var scope = servidor.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SigicDBcontext>();
        // Comprueba el aislamiento antes de crear la base.
        Assert.Equal(conexion, db.Database.GetConnectionString());
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task CrearSinDescripcionDevuelve400()
    {
        await AutenticarAdministrador();
        var respuesta = await cliente.PostAsJsonAsync("/api/incidencias",
            new { descripcion = "", ubicacion = "Parque" });
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task EstadoInvalidoDevuelve400()
    {
        await AutenticarAdministrador();
        var respuesta = await cliente.PatchAsJsonAsync("/api/incidencias/1/estado",
            new { nuevoEstado = "Inventado" });
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task CrearValidaSeGuardaComoPendiente()
    {
        await AutenticarAdministrador();
        var respuesta = await cliente.PostAsJsonAsync("/api/incidencias",
            new { descripcion = "Luz dañada", ubicacion = "Parque" });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var creada = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        int id = creada.GetProperty("id").GetInt32();
        var guardada = await cliente.GetFromJsonAsync<JsonElement>($"/api/incidencias/{id}");
        Assert.Equal("Pendiente", guardada.GetProperty("estado").GetString());
    }
    


    private async Task<int> CrearParaPrueba(string descripcion, string ubicacion)
    {
        
        var respuesta = await cliente.PostAsJsonAsync("/api/incidencias",
            new { descripcion, ubicacion });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var incidencia = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        return incidencia.GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task ListarDevuelveIncidenciasGuardadas()
    {
        await AutenticarAdministrador();
        await CrearParaPrueba("Luz dañada", "Parque");
        await CrearParaPrueba("Puerta rota", "Garita");
        var lista = await cliente.GetFromJsonAsync<JsonElement[]>("/api/incidencias");
        Assert.Equal(2, lista!.Length);
    }

    [Fact]
    public async Task FiltrarPorUbicacionYEstado()
    {
        await AutenticarAdministrador();
        int id = await CrearParaPrueba("Luz dañada", "Parque");
        await CrearParaPrueba("Banca rota", "Parque");
        int otroId = await CrearParaPrueba("Puerta rota", "Garita");

        foreach (int seleccionado in new[] { id, otroId })
        {
            var respuesta = await cliente.PatchAsJsonAsync($"/api/incidencias/{seleccionado}/estado",
                new { nuevoEstado = "Resuelta" });
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        }

        var lista = await cliente.GetFromJsonAsync<JsonElement[]>(
            "/api/incidencias?ubicacion=Parque&estado=Resuelta");
        var encontrada = Assert.Single(lista!);
        Assert.Equal(id, encontrada.GetProperty("id").GetInt32());
        Assert.Equal("Resuelta", encontrada.GetProperty("estado").GetString());
    }

    [Fact]
    public async Task ActualizarConservaIdYGuardaCambios()
    {
        await AutenticarAdministrador();
        int id = await CrearParaPrueba("Luz dañada", "Parque");
        var respuesta = await cliente.PutAsJsonAsync($"/api/incidencias/{id}",
            new { descripcion = "Luz reparada", ubicacion = "Garita" });
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var guardada = await cliente.GetFromJsonAsync<JsonElement>($"/api/incidencias/{id}");
        Assert.Equal(id, guardada.GetProperty("id").GetInt32());
        Assert.Equal("Luz reparada", guardada.GetProperty("descripcion").GetString());
        Assert.Equal("Garita", guardada.GetProperty("ubicacion").GetString());
    }

    [Fact]
    public async Task EliminarExigeAdministrador()
    {
        await AutenticarAdministrador();
        int id = await CrearParaPrueba("Luz dañada", "Parque");
        var url = $"/api/incidencias/{id}";
        const string password = "SoloUnaPrueba2026!";

        // 1. Sin sesión: 401.
        using var sinSesion = servidor.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false
        });
        var anonimo = await sinSesion.DeleteAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, anonimo.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(url)).StatusCode);

        // 2. Registramos dos usuarios de prueba.
        foreach (var correo in new[] { "residente@prueba.test", "admin@prueba.test" })
        {
            var registro = await cliente.PostAsJsonAsync("/api/auth/registro",
                new { nombre = "Prueba", correo, password });
            Assert.Equal(HttpStatusCode.Created, registro.StatusCode);
        }

        // Asignamos Administrador solo en la base temporal.
        using (var scope = servidor.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SigicDBcontext>();
            var admin = await db.Usuarios.SingleAsync(u => u.correo == "admin@prueba.test");
            admin.roles = "Administrador";
            await db.SaveChangesAsync();
        }

        // 3. Residente: 403 y la incidencia sigue existiendo.
        var loginResidente = await cliente.PostAsJsonAsync("/api/auth/login",
            new { correo = "residente@prueba.test", password });
        Assert.Equal(HttpStatusCode.OK, loginResidente.StatusCode);
        await RenovarCsrf();
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync(url)).StatusCode);

        // 4. Administrador: 204 y después 404.
        var loginAdmin = await cliente.PostAsJsonAsync("/api/auth/login",
            new { correo = "admin@prueba.test", password });
        Assert.Equal(HttpStatusCode.OK, loginAdmin.StatusCode);
        await RenovarCsrf();
        Assert.Equal(HttpStatusCode.NoContent, (await cliente.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task BuscarInexistenteDevuelve404()
    {
        await AutenticarAdministrador();
        var respuesta = await cliente.GetAsync("/api/incidencias/99999");
        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task ActualizarInexistenteDevuelve404()
    {
        await AutenticarAdministrador();
        var respuesta = await cliente.PutAsJsonAsync("/api/incidencias/99999",
            new { descripcion = "Prueba", ubicacion = "Parque" });
        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    private async Task AutenticarAdministrador()
    {
        await RenovarCsrf();
        const string correo = "admin-crud@ejemplo.com";
        const string password = "PruebaAdmin2026!";

        var registro = await cliente.PostAsJsonAsync("/api/auth/registro",
            new { nombre = "Admin de prueba", correo, password });
        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);

        using (var scope = servidor.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SigicDBcontext>();
            var admin = await db.Usuarios.SingleAsync(u => u.correo == correo);
            admin.roles = "Administrador";
            await db.SaveChangesAsync();
        }

        var login = await cliente.PostAsJsonAsync("/api/auth/login",
            new { correo, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        await RenovarCsrf();
    }


    [Fact]
    public async Task ListarSinSesionDevuelve401()
    {
        var respuesta = await cliente.GetAsync("/api/incidencias");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task CambiarEstadoExigeAdministrador()
    {
        await RenovarCsrf();
        const string correo = "residente@prueba.test";
        const string password = "PruebaResidente2026!";

        var registro = await cliente.PostAsJsonAsync("/api/auth/registro",
            new { nombre = "Residente de prueba", correo, password });
        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);

        var login = await cliente.PostAsJsonAsync("/api/auth/login",
            new { correo, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        await RenovarCsrf();

        int id = await CrearParaPrueba("Luz dañada", "Parque");
        var url = $"/api/incidencias/{id}/estado";
        var datos = new { nuevoEstado = "Resuelta" };

        var prohibido = await cliente.PatchAsJsonAsync(url, datos);
        Assert.Equal(HttpStatusCode.Forbidden, prohibido.StatusCode);

        var original = await cliente.GetFromJsonAsync<JsonElement>($"/api/incidencias/{id}");
        Assert.Equal("Pendiente", original.GetProperty("estado").GetString());

        
        await AutenticarAdministrador();
        var permitido = await cliente.PatchAsJsonAsync(url, datos);
        Assert.Equal(HttpStatusCode.OK, permitido.StatusCode);
    }


    private async Task RenovarCsrf()
    {
        var respuesta = await cliente.GetAsync("/api/auth/csrf");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        var datos = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        var token = datos.GetProperty("token").GetString()!;

        cliente.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        cliente.DefaultRequestHeaders.Add("X-XSRF-TOKEN", token);
    }

    [Fact]
    public async Task CrearSinTokenCsrfDevuelve400()
    {
        await AutenticarAdministrador();
        cliente.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");

        var respuesta = await cliente.PostAsJsonAsync("/api/incidencias",
            new { descripcion = "Prueba CSRF", ubicacion = "Parque" });
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);

        var error = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Token CSRF inválido o ausente.", error.GetProperty("error").GetString());

        var lista = await cliente.GetFromJsonAsync<JsonElement[]>("/api/incidencias");
        Assert.Empty(lista!);
    }


    [Fact]
    public async Task LoginExcesivoDevuelve429()
    {
        await RenovarCsrf();
        var datos = new {
            correo = "inexistente@prueba.test",
            password = "PruebaIncorrecta2026!"
        };

        for (int intento = 1; intento <= 5; intento++)
        {
            var respuesta = await cliente.PostAsJsonAsync("/api/auth/login", datos);
            Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        }

        var bloqueado = await cliente.PostAsJsonAsync("/api/auth/login", datos);
        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueado.StatusCode);
    }


    public void Dispose()
    {
        cliente.Dispose();
        servidor.Dispose();
        api.Dispose();
        if (File.Exists(ruta)) File.Delete(ruta);
    }


    
    [Fact]
    public async Task CambiarUbicacionExigeSesion()
    {
        await AutenticarAdministrador();
        int id = await CrearParaPrueba("Luz dañada", "Parque");
        var url = $"/api/incidencias/{id}";

        using var sinSesion = servidor.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = true
            });

        var csrf = await sinSesion.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        sinSesion.DefaultRequestHeaders.Add("X-XSRF-TOKEN",
            csrf.GetProperty("token").GetString()!);

        var datos = new { nuevaUbicacion = "Garita" };
        var anonimo = await sinSesion.PatchAsJsonAsync(url, datos);
        Assert.Equal(HttpStatusCode.Unauthorized, anonimo.StatusCode);

        var original = await cliente.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal("Parque", original.GetProperty("ubicacion").GetString());

        var autenticado = await cliente.PatchAsJsonAsync(url, datos);
        Assert.Equal(HttpStatusCode.OK, autenticado.StatusCode);
        var guardada = await cliente.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal("Garita", guardada.GetProperty("ubicacion").GetString());
    }

}