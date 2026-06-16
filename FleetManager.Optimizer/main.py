from fastapi import FastAPI, HTTPException
from pydantic import BaseModel
from typing import List, Optional
import requests

app = FastAPI(title="FleetManager Optimization Service - GIS Edition")

# ---------------------------------------------------------------------------
# MODELOS DE DATOS (Contratos de la API)
# ---------------------------------------------------------------------------

class WaypointInput(BaseModel):
    """Un punto de parada tal como lo envía .NET: solo el nombre/dirección."""
    name: str

class OptimizationRequest(BaseModel):
    """Cuerpo de la petición POST /optimize que recibimos desde el Worker de .NET."""
    route_id: str
    waypoints: List[WaypointInput]  # Ej: [{name: "Madrid"}, {name: "Málaga"}]

class WaypointResult(BaseModel):
    """Un punto de parada enriquecido con coordenadas reales."""
    name: str
    lat: float
    lon: float

class OptimizationResponse(BaseModel):
    """Respuesta completa que devolvemos a .NET, incluyendo la polilínea real de la carretera."""
    route_id: str
    status: str
    optimized_waypoints: List[WaypointResult]
    polyline: List[List[float]]  # Lista de pares [lat, lon] de la carretera real


# ---------------------------------------------------------------------------
# SERVICIO DE GEOCODING — Nominatim (OpenStreetMap, gratuito, sin API key)
# ---------------------------------------------------------------------------

NOMINATIM_URL = "https://nominatim.openstreetmap.org/search"
NOMINATIM_HEADERS = {
    # Nominatim exige un User-Agent identificativo (buenas prácticas de uso)
    "User-Agent": "FleetManagerSaaS/1.0 (contact@fleetmanager.dev)"
}

def geocode(place_name: str) -> WaypointResult:
    """
    Convierte un nombre de ciudad o dirección en coordenadas lat/lon
    usando la API gratuita de Nominatim (OpenStreetMap).
    
    Lanza HTTPException 422 si el lugar no puede ser encontrado.
    """
    params = {
        "q": place_name,
        "format": "json",
        "limit": 1,
    }
    response = requests.get(NOMINATIM_URL, params=params, headers=NOMINATIM_HEADERS, timeout=10)
    response.raise_for_status()
    
    results = response.json()
    if not results:
        raise HTTPException(
            status_code=422,
            detail=f"No se pudo geocodificar el lugar: '{place_name}'. "
                   f"Prueba con un nombre más específico (ej: 'Madrid, España')."
        )
    
    best_match = results[0]
    return WaypointResult(
        name=place_name,
        lat=float(best_match["lat"]),
        lon=float(best_match["lon"])
    )


# ---------------------------------------------------------------------------
# SERVICIO DE RUTAS — OSRM (Open Source Routing Machine, gratuito, sin API key)
# ---------------------------------------------------------------------------

OSRM_BASE_URL = "http://router.project-osrm.org/route/v1/driving"

def get_osrm_route(geocoded_waypoints: List[WaypointResult]) -> List[List[float]]:
    """
    Llama a la API pública de OSRM para obtener la ruta real por carretera
    entre todos los waypoints en el orden dado.
    
    Devuelve una lista de pares [lat, lon] que forman la polilínea de la ruta.
    """
    if len(geocoded_waypoints) < 2:
        raise HTTPException(
            status_code=422,
            detail="Se necesitan al menos 2 puntos para calcular una ruta."
        )
    
    # OSRM espera el formato: {lon},{lat};{lon},{lat};...  (OJO: lon primero, lat después)
    coordinates_str = ";".join(
        f"{wp.lon},{wp.lat}" for wp in geocoded_waypoints
    )
    
    url = f"{OSRM_BASE_URL}/{coordinates_str}"
    params = {
        "overview": "full",      # Polilínea completa y detallada de toda la ruta
        "geometries": "geojson", # Formato de respuesta: GeoJSON (arrays de [lon, lat])
    }
    
    response = requests.get(url, params=params, timeout=30)
    response.raise_for_status()
    
    data = response.json()
    
    if data.get("code") != "Ok" or not data.get("routes"):
        raise HTTPException(
            status_code=502,
            detail=f"OSRM no pudo calcular la ruta. Código: {data.get('code')}. "
                   f"Verifica que los puntos sean accesibles por carretera."
        )
    
    # GeoJSON devuelve coordenadas como [lon, lat] — las invertimos a [lat, lon] para Leaflet
    geojson_coords = data["routes"][0]["geometry"]["coordinates"]
    polyline = [[coord[1], coord[0]] for coord in geojson_coords]
    
    return polyline


# ---------------------------------------------------------------------------
# ENDPOINT PRINCIPAL — POST /optimize
# ---------------------------------------------------------------------------

@app.post("/optimize", response_model=OptimizationResponse)
def optimize_route(request: OptimizationRequest):
    """
    Orquesta el pipeline completo de optimización GIS:
    
    1. Geocoding: Convierte cada nombre de parada a coordenadas lat/lon (Nominatim)
    2. [Futuro] Optimización del orden: TSP/OR-Tools para encontrar el orden óptimo
    3. Routing: Calcula la ruta real por carretera (OSRM) con polilínea detallada
    
    Recibe: {route_id, waypoints: [{name: "Ciudad"},...]}
    Devuelve: {route_id, status, optimized_waypoints: [{name, lat, lon},...], polyline: [[lat,lon],...]}
    """
    if len(request.waypoints) < 2:
        raise HTTPException(
            status_code=422,
            detail="Una ruta necesita al menos un Origen y un Destino."
        )
    
    # PASO 1: Geocodificar todos los waypoints en paralelo conceptual
    geocoded: List[WaypointResult] = []
    for wp in request.waypoints:
        geocoded_wp = geocode(wp.name)
        geocoded.append(geocoded_wp)
    
    # PASO 2: [Placeholder para futura optimización del orden con OR-Tools]
    # Por ahora mantenemos el orden que viene: Origen → Paradas Intermedias → Destino
    # En la siguiente iteración aquí aplicaremos el algoritmo TSP
    optimized_order = geocoded
    
    # PASO 3: Calcular la ruta real por carretera con OSRM
    polyline = get_osrm_route(optimized_order)
    
    return OptimizationResponse(
        route_id=request.route_id,
        status="optimized",
        optimized_waypoints=optimized_order,
        polyline=polyline
    )


# ---------------------------------------------------------------------------
# ENDPOINT DE SALUD — GET /health
# ---------------------------------------------------------------------------

@app.get("/health")
def health_check():
    """Permite al Worker de .NET verificar que el microservicio está vivo."""
    return {"status": "ok", "service": "FleetManager Optimization Service - GIS Edition"}