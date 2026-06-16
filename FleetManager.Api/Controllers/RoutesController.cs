using FleetManager.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;

// --- USINGS DE QUESTPDF ---
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using QuestPDF.Helpers;
// --------------------------

namespace FleetManager.Api.Controllers;

// ---------------------------------------------------------------------------
// DTOs locales para deserializar el nuevo OptimizedWaypointsJson (formato GIS)
// ---------------------------------------------------------------------------

file class PdfGeoWaypoint
{
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("lat")]  public double Lat  { get; set; }
    [JsonPropertyName("lon")]  public double Lon  { get; set; }
}

file class PdfOptimizationResult
{
    [JsonPropertyName("route_id")]            public string           RouteId            { get; set; } = string.Empty;
    [JsonPropertyName("status")]              public string           Status             { get; set; } = string.Empty;
    [JsonPropertyName("optimized_waypoints")] public List<PdfGeoWaypoint> OptimizedWaypoints { get; set; } = new();
    [JsonPropertyName("polyline")]            public List<List<double>> Polyline          { get; set; } = new();
}

// ---------------------------------------------------------------------------

[ApiController]
[Route("api/[controller]")]
public class RoutesController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public RoutesController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<FleetManager.Domain.Entities.Route>>> GetRoutes()
    {
        return await _context.Routes.OrderByDescending(r => r.CreatedAt).ToListAsync();
    }

    [HttpPost]
    public async Task<ActionResult<FleetManager.Domain.Entities.Route>> CreateRoute(FleetManager.Domain.Entities.Route route)
    {
        // IntermediateWaypointsJson llega desde Angular con el JSON de paradas intermedias
        // OptimizedWaypointsJson debe estar vacío para que el Worker lo detecte como pendiente
        route.OptimizedWaypointsJson = string.Empty;
        route.CreatedAt = DateTime.UtcNow;

        _context.Routes.Add(route);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetRoutes), new { id = route.Id }, route);
    }

    [HttpGet("{id}/pdf")]
    public async Task<IActionResult> ExportRouteToPdf(Guid id)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        var route = await _context.Routes.FindAsync(id);
        if (route == null) return NotFound("La ruta no existe.");

        // Deserializar el nuevo formato GIS (PdfOptimizationResult), no el antiguo List<string>
        PdfOptimizationResult? optimization = null;
        if (!string.IsNullOrEmpty(route.OptimizedWaypointsJson))
        {
            try
            {
                optimization = JsonSerializer.Deserialize<PdfOptimizationResult>(route.OptimizedWaypointsJson);
            }
            catch
            {
                // Si el JSON no se puede parsear, generamos el PDF sin paradas
                optimization = null;
            }
        }

        // Calcular distancia total aproximada de la polilínea (en km)
        double totalKm = 0;
        if (optimization?.Polyline != null && optimization.Polyline.Count > 1)
        {
            for (int i = 0; i < optimization.Polyline.Count - 1; i++)
            {
                totalKm += HaversineKm(
                    optimization.Polyline[i][0],   optimization.Polyline[i][1],
                    optimization.Polyline[i+1][0], optimization.Polyline[i+1][1]);
            }
        }

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(36);
                page.Size(PageSizes.A4);

                // ── Cabecera ──────────────────────────────────────────────
                page.Header().PaddingBottom(12).Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("HOJA DE RUTA OPTIMIZADA")
                            .FontSize(22).Bold().FontColor("#1d4ed8");
                        col.Item().Text($"ID de Control: {route.Id}")
                            .FontSize(9).FontColor("#64748b");
                    });
                    row.ConstantItem(80).AlignRight().AlignMiddle()
                        .Text("FleetManager").FontSize(11).Bold().FontColor("#94a3b8");
                });

                // ── Contenido ─────────────────────────────────────────────
                page.Content().PaddingTop(8).Column(col =>
                {
                    // Bloque informativo del conductor
                    col.Item().Background("#f1f5f9").Padding(12).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("CONDUCTOR").FontSize(9).FontColor("#64748b").Bold();
                            c.Item().Text(route.DriverName).FontSize(16).Bold();
                        });
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("FECHA DE EMISIÓN").FontSize(9).FontColor("#64748b").Bold();
                            c.Item().Text(route.CreatedAt.ToString("dd/MM/yyyy HH:mm") + " UTC").FontSize(13);
                        });
                        if (totalKm > 0)
                        {
                            row.RelativeItem().Column(c =>
                            {
                                c.Item().Text("DISTANCIA APROX.").FontSize(9).FontColor("#64748b").Bold();
                                c.Item().Text($"{totalKm:F1} km").FontSize(16).Bold().FontColor("#1d4ed8");
                            });
                        }
                    });

                    col.Item().PaddingTop(20).Text("ITINERARIO DE PARADAS")
                        .FontSize(11).Bold().FontColor("#334155");
                    col.Item().PaddingBottom(8).LineHorizontal(1).LineColor("#e2e8f0");

                    if (optimization?.OptimizedWaypoints != null && optimization.OptimizedWaypoints.Count > 0)
                    {
                        int step = 1;
                        foreach (var wp in optimization.OptimizedWaypoints)
                        {
                            bool isFirst = step == 1;
                            bool isLast  = step == optimization.OptimizedWaypoints.Count;
                            string badge = isFirst ? "ORIGEN" : isLast ? "DESTINO" : $"PARADA {step - 1}";
                            string color = isFirst ? "#16a34a" : isLast ? "#dc2626" : "#d97706";

                            col.Item().PaddingVertical(6).Row(row =>
                            {
                                row.ConstantItem(70).Background(color).Padding(4)
                                    .AlignCenter().AlignMiddle()
                                    .Text(badge).FontSize(8).Bold().FontColor("#ffffff");

                                row.RelativeItem().PaddingLeft(10).Column(c =>
                                {
                                    c.Item().Text(wp.Name).FontSize(13).Bold();
                                    c.Item().Text($"Lat: {wp.Lat:F4}  Lon: {wp.Lon:F4}")
                                        .FontSize(9).FontColor("#94a3b8");
                                });
                            });

                            if (!isLast)
                            {
                                col.Item().PaddingLeft(35).Text("↓").FontSize(16).FontColor("#cbd5e1");
                            }
                            step++;
                        }
                    }
                    else
                    {
                        col.Item().PaddingVertical(10)
                            .Text("⚠️ Esta ruta aún no ha sido optimizada por Python.")
                            .FontColor("#92400e").Italic();
                    }
                });

                // ── Pie de página ─────────────────────────────────────────
                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("FleetManager SaaS  •  Página ").FontSize(9).FontColor("#94a3b8");
                    x.CurrentPageNumber().FontSize(9).FontColor("#94a3b8");
                    x.Span(" de ").FontSize(9).FontColor("#94a3b8");
                    x.TotalPages().FontSize(9).FontColor("#94a3b8");
                });
            });
        });

        var pdfBytes = document.GeneratePdf();
        return File(pdfBytes, "application/pdf", $"Ruta_{route.DriverName}_{DateTime.UtcNow:yyyyMMdd}.pdf");
    }

    // ── Fórmula de Haversine para calcular distancia entre dos coords (km) ──
    private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371.0;
        var dLat = (lat2 - lat1) * Math.PI / 180;
        var dLon = (lon2 - lon1) * Math.PI / 180;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
              + Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180)
              * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }
}