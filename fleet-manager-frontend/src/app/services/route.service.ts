import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

// ---------------------------------------------------------------------------
// Interfaces que reflejan el contrato JSON de Python → .NET → Angular
// ---------------------------------------------------------------------------

/** Waypoint geocodificado: nombre + coordenadas reales de Nominatim */
export interface GeoWaypoint {
  name: string;
  lat: number;
  lon: number;
}

/** Resultado completo del pipeline GIS de Python (guardado en OptimizedWaypointsJson) */
export interface OptimizationResult {
  route_id: string;
  status: string;
  optimized_waypoints: GeoWaypoint[];
  /** Lista de pares [lat, lon] de la ruta real por carretera (OSRM) */
  polyline: [number, number][];
}

/** Entidad Route tal como la devuelve la API de .NET */
export interface RouteData {
  id?: string;
  driverName: string;
  origin: string;
  destination: string;
  /** JSON array de strings con las paradas intermedias: '["Córdoba","Sevilla"]' */
  intermediateWaypointsJson?: string;
  /** JSON del OptimizationResult completo, vacío mientras está pendiente */
  optimizedWaypointsJson?: string;
  createdAt?: string;

  // Campo calculado en frontend (no viene de la API) para evitar parsear JSON repetidamente
  parsedOptimization?: OptimizationResult;
}

// ---------------------------------------------------------------------------
// Servicio HTTP
// ---------------------------------------------------------------------------

@Injectable({
  providedIn: 'root'
})
export class RouteService {
  private http = inject(HttpClient);
  private apiUrl = 'http://localhost:5164/api/routes';

  getRoutes(): Observable<RouteData[]> {
    return this.http.get<RouteData[]>(this.apiUrl);
  }

  createRoute(route: RouteData): Observable<RouteData> {
    return this.http.post<RouteData>(this.apiUrl, route);
  }

  /** Parsea el OptimizationResult del JSON guardado en BD, si existe */
  parseOptimization(route: RouteData): OptimizationResult | null {
    if (!route.optimizedWaypointsJson) return null;
    try {
      return JSON.parse(route.optimizedWaypointsJson) as OptimizationResult;
    } catch {
      return null;
    }
  }
}