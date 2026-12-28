Console.WriteLine("SIGIC INICIA");



Console.WriteLine("--------------------------------");
Console.WriteLine("//////////////////////////////////");
Console.WriteLine("---------INCIDENCIA 1-----------");
Console.WriteLine("//////////////////////////////////");
Console.WriteLine("--------------------------------");

var incidencia = new Incidencia("Ascensor no funciona", "Torre A", DateTime.Now);
Console.WriteLine($"Descripcion: {incidencia.descripcion}");
Console.WriteLine($"Ubicacion: {incidencia.ubicacion}");
Console.WriteLine($"Fecha: {incidencia.fecha}");


Console.WriteLine("--------------------------------");
Console.WriteLine("//////////////////////////////////");
Console.WriteLine("---------INCIDENCIA 2-----------");
Console.WriteLine("//////////////////////////////////");
Console.WriteLine("--------------------------------");

var incidencia2 = new Incidencia("Puerta rota", "Torre B", DateTime.Now);
Console.WriteLine($"Descripcion: {incidencia2.descripcion}");
Console.WriteLine($"Ubicacion: {incidencia2.ubicacion}");
Console.WriteLine($"Fecha: {incidencia2.fecha}");