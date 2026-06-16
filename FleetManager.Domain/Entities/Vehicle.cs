namespace FleetManager.Domain.Entities;

public class Vehicle
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Plate { get; set; } = string.Empty; // Matrícula
    public string Model { get; set; } = string.Empty;
    public double MaxLoadCapacity { get; set; } // En kg o m³
    public bool IsActive { get; set; } = true;

    // Relación: Un vehículo puede tener asignadas muchas rutas
    public ICollection<Route> Routes { get; set; } = new List<Route>();
}