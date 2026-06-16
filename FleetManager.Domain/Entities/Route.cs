namespace FleetManager.Domain.Entities;

public class Route
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string DriverName { get; set; } = string.Empty;
    public string Origin { get; set; } = string.Empty;
    public string Destination { get; set; } = string.Empty;
    
    // Paradas intermedias introducidas por el usuario (JSON array de strings)
    // Ejemplo: ["Córdoba", "Sevilla"]
    public string IntermediateWaypointsJson { get; set; } = string.Empty;

    // Resultado completo de Python: waypoints geocodificados + polilínea OSRM
    // Almacena el JSON completo de OptimizationResponse de Python
    public string OptimizedWaypointsJson { get; set; } = string.Empty; 
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Clave foránea hacia Vehículo (Opcional)
    public Guid? VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }
}