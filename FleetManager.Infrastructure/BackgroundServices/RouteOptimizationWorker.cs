using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using FleetManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FleetManager.Infrastructure.BackgroundServices;

public class RouteOptimizationWorker : BackgroundService
{
    private readonly ILogger<RouteOptimizationWorker> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpClientFactory;

    // Opciones de serialización: snake_case para compatibilidad con Python/FastAPI
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public RouteOptimizationWorker(
        ILogger<RouteOptimizationWorker> logger,
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpClientFactory)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _httpClientFactory = httpClientFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Servicio GIS de Optimización de Rutas iniciado.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                // 1. Buscar la primera ruta pendiente de optimizar
                var pendingRoute = await context.Routes
                    .FirstOrDefaultAsync(r => r.OptimizedWaypointsJson == string.Empty, stoppingToken);

                if (pendingRoute != null)
                {
                    _logger.LogInformation("Procesando ruta GIS para ID: {Id}...", pendingRoute.Id);

                    // 2. Construir la lista completa de waypoints:
                    //    Origen → [Paradas Intermedias] → Destino
                    var allWaypointNames = new List<string> { pendingRoute.Origin };

                    if (!string.IsNullOrEmpty(pendingRoute.IntermediateWaypointsJson))
                    {
                        var intermediates = JsonSerializer.Deserialize<List<string>>(
                            pendingRoute.IntermediateWaypointsJson);
                        if (intermediates != null)
                            allWaypointNames.AddRange(intermediates);
                    }

                    allWaypointNames.Add(pendingRoute.Destination);

                    // 3. Preparar el payload con el formato que espera el nuevo Python
                    var payload = new OptimizationPayload
                    {
                        RouteId = pendingRoute.Id.ToString(),
                        Waypoints = allWaypointNames
                            .Select(name => new WaypointInput { Name = name })
                            .ToList()
                    };

                    // 4. Llamar al microservicio Python
                    var client = _httpClientFactory.CreateClient();
                    var response = await client.PostAsJsonAsync(
                        "http://localhost:8000/optimize",
                        payload,
                        _jsonOptions,
                        stoppingToken);

                    if (response.IsSuccessStatusCode)
                    {
                        // 5. Deserializar la respuesta GIS completa de Python
                        var result = await response.Content
                            .ReadFromJsonAsync<PythonGeoResponse>(_jsonOptions, stoppingToken);

                        if (result != null)
                        {
                            // 6. Guardar el JSON completo (waypoints geocodificados + polilínea)
                            //    Angular lo parsea directamente para renderizar el mapa Leaflet
                            pendingRoute.OptimizedWaypointsJson = JsonSerializer.Serialize(result, _jsonOptions);
                            await context.SaveChangesAsync(stoppingToken);

                            _logger.LogInformation(
                                "✅ Ruta {Id} optimizada: {Count} waypoints, {Points} puntos de polilínea.",
                                pendingRoute.Id,
                                result.OptimizedWaypoints.Count,
                                result.Polyline.Count);
                        }
                    }
                    else
                    {
                        var errorBody = await response.Content.ReadAsStringAsync(stoppingToken);
                        _logger.LogWarning(
                            "Python respondió con error {Code}: {Body}",
                            response.StatusCode, errorBody);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error en el bucle de optimización GIS.");
            }

            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }
}

// ---------------------------------------------------------------------------
// DTOs del Worker: Payload enviado a Python
// ---------------------------------------------------------------------------

/// <summary>Punto de parada tal como se envía a Python (solo nombre/dirección).</summary>
public class WaypointInput
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

/// <summary>Cuerpo del POST a /optimize en Python.</summary>
public class OptimizationPayload
{
    [JsonPropertyName("route_id")]
    public string RouteId { get; set; } = string.Empty;

    [JsonPropertyName("waypoints")]
    public List<WaypointInput> Waypoints { get; set; } = new();
}

// ---------------------------------------------------------------------------
// DTOs del Worker: Respuesta GIS completa recibida desde Python
// ---------------------------------------------------------------------------

/// <summary>Waypoint geocodificado con coordenadas reales devuelto por Python.</summary>
public class GeoWaypoint
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("lat")]
    public double Lat { get; set; }

    [JsonPropertyName("lon")]
    public double Lon { get; set; }
}

/// <summary>
/// Respuesta completa de Python tras el pipeline: Nominatim geocoding + OSRM routing.
/// Este objeto se serializa completo y se guarda en OptimizedWaypointsJson.
/// </summary>
public class PythonGeoResponse
{
    [JsonPropertyName("route_id")]
    public string RouteId { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    /// <summary>Paradas ordenadas con coordenadas lat/lon reales.</summary>
    [JsonPropertyName("optimized_waypoints")]
    public List<GeoWaypoint> OptimizedWaypoints { get; set; } = new();

    /// <summary>
    /// Polilínea de la ruta real por carretera: lista de pares [lat, lon].
    /// Puede contener cientos de puntos intermedios de la carretera real.
    /// </summary>
    [JsonPropertyName("polyline")]
    public List<List<double>> Polyline { get; set; } = new();
}