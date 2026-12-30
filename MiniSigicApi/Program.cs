using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<SigicDBcontext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Sigic")
        ?? "Data Source=mini-sigic.db"));
builder.Services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = false;
    });

builder.Services.AddAuthorization();

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});


builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", contexto =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});


var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.Use(async (contexto, siguiente) =>
{
    var metodo = contexto.Request.Method;
    if (contexto.Request.Path.StartsWithSegments("/api") &&
        (HttpMethods.IsPost(metodo) || HttpMethods.IsPut(metodo) ||
         HttpMethods.IsPatch(metodo) || HttpMethods.IsDelete(metodo)))
    {
        var antiforgery = contexto.RequestServices.GetRequiredService<IAntiforgery>();

        if (!await antiforgery.IsRequestValidAsync(contexto))
        {
            contexto.Response.StatusCode = 400;
            await contexto.Response.WriteAsJsonAsync(new { error = "Token CSRF inválido o ausente." });
            return;
        }
    }

    await siguiente(contexto);
});

// Inyectar el contexto de la base de datos
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<SigicDBcontext>();
    //db.Database.EnsureCreated();
}

// Inicializar la lista de incidencias
var incidencias = new List<Incidencia>();
incidencias.Add(new Incidencia("Ascensor dañado", "Torre A", DateTime.Now));
incidencias.Add(new Incidencia("Puerta rota", "Torre B", DateTime.Now));




app.MapGet("/api/incidencias", (SigicDBcontext db, string? ubicacion, string? estado) =>
{
    var consulta = db.Incidencias.AsQueryable();

    if (!string.IsNullOrWhiteSpace(ubicacion))
    {
        var filtro = ubicacion.Trim();
        consulta = consulta.Where(i => i.ubicacion.Contains(filtro));
    }

    if (!string.IsNullOrWhiteSpace(estado))
    {
        consulta = consulta.Where(i => i.estado == estado);
    }

    return consulta.ToListAsync();
}).RequireAuthorization().DisableCookieRedirect();

app.MapGet("/api/incidencias/{id:int}", async (int id, SigicDBcontext db) =>
{
    var incidencia = await db.Incidencias.FindAsync(id);
    return incidencia is null ? Results.NotFound() : Results.Ok(incidencia);
}).RequireAuthorization().DisableCookieRedirect();

app.MapPost("/api/incidencias", async (CrearIncidencia crearIncidencia, SigicDBcontext db) =>
{
    if (string.IsNullOrWhiteSpace(crearIncidencia.descripcion) ||
        string.IsNullOrWhiteSpace(crearIncidencia.ubicacion))
    {
        return Results.BadRequest(new
        {
            error = "La descripción y la ubicación son obligatorias."
        });
    }

    var nuevaIncidencia = new Incidencia(
        crearIncidencia.descripcion, crearIncidencia.ubicacion, DateTime.Now);
    db.Incidencias.Add(nuevaIncidencia);
    await db.SaveChangesAsync();
    return Results.Json(nuevaIncidencia, statusCode: 201);
}).RequireAuthorization().DisableCookieRedirect();

app.MapPatch("/api/incidencias/{id:int}", async (int id, CambiarUbicacionIncidencia datos, SigicDBcontext db) =>
{
    if (string.IsNullOrWhiteSpace(datos.nuevaUbicacion))
    {
        return Results.BadRequest(new { error = "La ubicación es obligatoria." });
    }

    var incidencia = await db.Incidencias.FindAsync(id);
    if (incidencia is null)
    {
        return Results.NotFound();
    }

    incidencia.ubicacion = datos.nuevaUbicacion;
    await db.SaveChangesAsync();
    return Results.Ok(incidencia);
}).RequireAuthorization().DisableCookieRedirect();

/*
app.MapPut("/api/incidencias/{id:int}", async (int id, Incidencia incidenciaActualizada, SigicDBcontext db) =>
{
    if (id != incidenciaActualizada.Id)
    {
        return Results.BadRequest(new { error = "El ID de la incidencia no coincide." });
    }

    var incidenciaExistente = await db.Incidencias.FindAsync(id);
    if (incidenciaExistente is null)
    {
        return Results.NotFound();
    }

    incidenciaExistente.descripcion = incidenciaActualizada.descripcion;
    incidenciaExistente.ubicacion = incidenciaActualizada.ubicacion;
    incidenciaExistente.fechaCreacion = incidenciaActualizada.fechaCreacion;

    await db.SaveChangesAsync();
    return Results.Ok(incidenciaExistente);
});
*/

app.MapPut("/api/incidencias/{id:int}", async (int id, CrearIncidencia datos, SigicDBcontext db) =>
{
    if (string.IsNullOrWhiteSpace(datos.descripcion) ||
        string.IsNullOrWhiteSpace(datos.ubicacion))
    {
        return Results.BadRequest(new { error = "La descripción y la ubicación son obligatorias." });
    }

    var incidencia = await db.Incidencias.FindAsync(id);
    if (incidencia is null)
    {
        return Results.NotFound();
    }

    incidencia.descripcion = datos.descripcion;
    incidencia.ubicacion = datos.ubicacion;
    await db.SaveChangesAsync();
    return Results.Ok(incidencia);
}).RequireAuthorization().DisableCookieRedirect();


app.MapPatch("/api/incidencias/{id:int}/estado", async (int id, CambiarEstadoIncidencia datos, SigicDBcontext db) =>
{
    if (datos.nuevoEstado is not ("Pendiente" or "En atención" or "Resuelta"))
    {
        return Results.BadRequest(new { error = "Estado no válido." });
    }

    var incidencia = await db.Incidencias.FindAsync(id);
    if (incidencia is null)
    {
        return Results.NotFound();
    }

    incidencia.estado = datos.nuevoEstado;
    await db.SaveChangesAsync();
    return Results.Ok(incidencia);
}).RequireAuthorization(p => p.RequireRole("Administrador")).DisableCookieRedirect();

app.MapDelete("/api/incidencias/{id:int}", async (int id, SigicDBcontext db) =>
{
    var incidencia = await db.Incidencias.FindAsync(id);
    if (incidencia is null)
    {
        return Results.NotFound();
    }

    db.Incidencias.Remove(incidencia);
    await db.SaveChangesAsync();
    return Results.NoContent();

}).RequireAuthorization(p => p.RequireRole("Administrador")).DisableCookieRedirect();



app.MapPost("/api/auth/registro", async (registrarUsuario datos, SigicDBcontext db, IPasswordHasher<Usuario> hasher) =>
{
    if (string.IsNullOrWhiteSpace(datos.nombre) ||
        string.IsNullOrWhiteSpace(datos.correo) ||
        string.IsNullOrWhiteSpace(datos.password))
    {
        return Results.BadRequest(new { error = "Todos los campos son obligatorios." });
    }

    var correo = datos.correo.Trim().ToLowerInvariant();
    if (await db.Usuarios.AnyAsync(u => u.correo == correo))
    {
        return Results.Conflict("El correo ya está registrado.");
    }

    if (datos.password.Length < 15)
    {
        return Results.BadRequest(new { error = "La contraseña debe tener al menos 15 caracteres." });
    }


    var usuario = new Usuario();
    usuario.nombre = datos.nombre.Trim();
    usuario.correo = correo;
    usuario.roles = "Residente";

    usuario.passwordHash = hasher.HashPassword(usuario, datos.password);

    await db.Usuarios.AddAsync(usuario);
    await db.SaveChangesAsync();

    return Results.Created($"/api/auth/usuarios/{usuario.id}", new { usuario.id, usuario.nombre, usuario.correo, usuario.roles });

});

app.MapPost("/api/auth/login", async (IniciarSesionUsuario datos, SigicDBcontext db, IPasswordHasher<Usuario> hasher, HttpContext httpContext) =>
{
    if (string.IsNullOrWhiteSpace(datos.correo) || string.IsNullOrWhiteSpace(datos.password))
    {
        return Results.BadRequest(new { error = "Correo y contraseña son obligatorios." });
    }

    var correo = datos.correo.Trim().ToLowerInvariant();
    var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.correo == correo);
    if (usuario is null)
    {
        return Results.Unauthorized();
    }

    var resultado = hasher.VerifyHashedPassword(usuario, usuario.passwordHash, datos.password);
    if (resultado == PasswordVerificationResult.Failed)
    {
        return Results.Unauthorized();
    }

    var claims = new List<Claim>
    {
        new Claim(ClaimTypes.NameIdentifier, usuario.id.ToString()),
        new Claim(ClaimTypes.Name, usuario.nombre),
        new Claim(ClaimTypes.Role, usuario.roles)
    };

    var identidad = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
    var principal = new ClaimsPrincipal(identidad);

    await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

    return Results.Ok(new { usuario.id, usuario.nombre, usuario.correo, usuario.roles });
}).RequireRateLimiting("login");


app.MapGet("/api/auth/me", (HttpContext contexto) =>
{
    return Results.Ok(new
    {
        id = contexto.User.FindFirstValue(ClaimTypes.NameIdentifier),
        nombre = contexto.User.Identity?.Name,
        roles = contexto.User.FindFirstValue(ClaimTypes.Role)
    });
}).RequireAuthorization().DisableCookieRedirect();

app.MapPost("/api/auth/logout", async (HttpContext contexto) =>
{
    await contexto.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.NoContent();
}).RequireAuthorization().DisableCookieRedirect();


app.MapGet("/api/auth/csrf", (HttpContext contexto, IAntiforgery antiforgery) =>
{
    var tokens = antiforgery.GetAndStoreTokens(contexto);

    contexto.Response.Cookies.Append("XSRF-TOKEN", tokens.RequestToken!, new CookieOptions
    {
        HttpOnly = false,
        SameSite = SameSiteMode.Strict,
        Secure = contexto.Request.IsHttps || !app.Environment.IsDevelopment(),
        Path = "/"
    });

    return Results.Ok(new { token = tokens.RequestToken });
});

app.Run();

record CrearIncidencia(
    string descripcion,
    string ubicacion
);

record CambiarUbicacionIncidencia(
    string nuevaUbicacion
);

record CambiarEstadoIncidencia(
    string nuevoEstado
);

record registrarUsuario(
    string nombre,
    string correo,
    string password
);


record IniciarSesionUsuario(
    string correo,
    string password
);



public partial class Program { }