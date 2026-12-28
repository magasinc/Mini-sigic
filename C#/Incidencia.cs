public class Incidencia
{
    
    public String descripcion { get; set; } = "";
    public String ubicacion { get; set; } = "";
    public DateTime fecha { get; set; } = DateTime.Now;

    public Incidencia(String descripcion, String ubicacion, DateTime fecha)
    {
        this.descripcion = descripcion;
        this.ubicacion = ubicacion;
        this.fecha = fecha;
    }
    
}