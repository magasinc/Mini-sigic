using Microsoft.EntityFrameworkCore;

public class SigicDBcontext(DbContextOptions<SigicDBcontext> options)
    : DbContext(options)

    
{
    
    public DbSet<Incidencia> Incidencias => Set<Incidencia>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
}