import {
  Component,
  Input,
  OnChanges,
  OnDestroy,
  SimpleChanges,
  ElementRef,
  ViewChild,
  AfterViewInit,
  NgZone,
} from '@angular/core';
import * as L from 'leaflet';
import { OptimizationResult } from '../../services/route.service';

// ---------------------------------------------------------------------------
// Fix: Leaflet no encuentra los iconos por defecto al usarse con Webpack/Angular
// ---------------------------------------------------------------------------
const iconDefault = L.icon({
  iconUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon.png',
  iconRetinaUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon-2x.png',
  shadowUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-shadow.png',
  iconSize: [25, 41],
  iconAnchor: [12, 41],
  popupAnchor: [1, -34],
  shadowSize: [41, 41],
});
L.Marker.prototype.options.icon = iconDefault;

// Íconos personalizados por tipo de parada
function createStopIcon(label: string, color: string): L.DivIcon {
  return L.divIcon({
    className: '',
    html: `
      <div style="
        background: ${color};
        color: white;
        border-radius: 50%;
        width: 32px;
        height: 32px;
        display: flex;
        align-items: center;
        justify-content: center;
        font-size: 13px;
        font-weight: 700;
        border: 3px solid white;
        box-shadow: 0 2px 8px rgba(0,0,0,0.4);
        font-family: 'Inter', sans-serif;
      ">${label}</div>
    `,
    iconSize: [32, 32],
    iconAnchor: [16, 16],
    popupAnchor: [0, -20],
  });
}

@Component({
  selector: 'app-map-view',
  standalone: true,
  template: `
    <div #mapContainer class="map-container"></div>
  `,
  styles: [`
    .map-container {
      width: 100%;
      height: 100%;
      min-height: 400px;
      border-radius: 12px;
      overflow: hidden;
    }
  `],
})
export class MapViewComponent implements AfterViewInit, OnChanges, OnDestroy {
  @ViewChild('mapContainer', { static: true }) mapContainer!: ElementRef;
  @Input() optimization: OptimizationResult | null = null;

  private map: L.Map | null = null;
  private routeLayer: L.LayerGroup = L.layerGroup();

  constructor(private zone: NgZone) {}

  ngAfterViewInit(): void {
    // Inicializar el mapa fuera de la zona de Angular para mejor rendimiento
    this.zone.runOutsideAngular(() => {
      this.initMap();
    });
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['optimization'] && this.map) {
      this.zone.runOutsideAngular(() => {
        this.renderRoute();
      });
    }
  }

  ngOnDestroy(): void {
    if (this.map) {
      this.map.remove();
      this.map = null;
    }
  }

  private initMap(): void {
    if (this.map) return;

    this.map = L.map(this.mapContainer.nativeElement, {
      center: [40.4168, -3.7038], // Madrid por defecto
      zoom: 6,
      zoomControl: true,
    });

    // Tile layer oscuro: CartoDB Dark Matter — máxima legibilidad para repartidores
    L.tileLayer('https://{s}.basemaps.cartocdn.com/dark_all/{z}/{x}/{y}{r}.png', {
      attribution: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors © <a href="https://carto.com/">CARTO</a>',
      maxZoom: 19,
    }).addTo(this.map);

    this.routeLayer.addTo(this.map);

    if (this.optimization) {
      this.renderRoute();
    }
  }

  private renderRoute(): void {
    if (!this.map || !this.optimization) return;

    // Limpiar capas anteriores
    this.routeLayer.clearLayers();

    const { optimized_waypoints, polyline } = this.optimization;

    if (!optimized_waypoints?.length || !polyline?.length) return;

    // 1. Dibujar la polilínea de la ruta real (carretera OSRM)
    const routeLine = L.polyline(polyline as L.LatLngExpression[], {
      color: '#3b82f6',       // Azul eléctrico
      weight: 5,
      opacity: 0.9,
      lineJoin: 'round',
      lineCap: 'round',
    });
    this.routeLayer.addLayer(routeLine);

    // Efecto glow: segunda línea más ancha y transparente
    const glowLine = L.polyline(polyline as L.LatLngExpression[], {
      color: '#93c5fd',
      weight: 10,
      opacity: 0.25,
      lineJoin: 'round',
      lineCap: 'round',
    });
    this.routeLayer.addLayer(glowLine);

    // 2. Añadir marcadores para cada parada
    optimized_waypoints.forEach((wp, index) => {
      const isFirst = index === 0;
      const isLast = index === optimized_waypoints.length - 1;

      let label: string;
      let color: string;

      if (isFirst) {
        label = '🚀';
        color = '#22c55e'; // Verde: origen
      } else if (isLast) {
        label = '🏁';
        color = '#ef4444'; // Rojo: destino
      } else {
        label = String(index);
        color = '#f59e0b'; // Ámbar: parada intermedia
      }

      const marker = L.marker([wp.lat, wp.lon], {
        icon: createStopIcon(label, color),
      });

      marker.bindPopup(`
        <div style="font-family: 'Inter', sans-serif; padding: 4px;">
          <strong style="font-size: 14px;">${wp.name}</strong><br>
          <span style="color: #6b7280; font-size: 12px;">
            ${wp.lat.toFixed(4)}, ${wp.lon.toFixed(4)}
          </span>
        </div>
      `);

      this.routeLayer.addLayer(marker);
    });

    // 3. Ajustar el zoom para que toda la ruta sea visible
    const bounds = routeLine.getBounds();
    if (bounds.isValid()) {
      this.map.fitBounds(bounds, { padding: [30, 30], animate: true });
    }
  }
}
