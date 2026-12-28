using Microsoft.EntityFrameworkCore;

[Index(nameof(correo), IsUnique = true)]
public class Usuario
{
    public int id { get; set; }
    public String nombre { get; set; } = "";
    public String correo { get; set; } = "";
    public String passwordHash { get; set; } = "";
    
    public String roles { get; set; } = "Residente";

   
    
}