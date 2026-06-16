import { Component, OnInit, OnDestroy, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouteService, RouteData, OptimizationResult } from '../../services/route.service';
import { MapViewComponent } from '../map-view/map-view.component';

@Component({
  selector: 'app-route-manager',
  standalone: true,
  imports: [FormsModule, MapViewComponent],
  templateUrl: './route-manager.component.html',
  styleUrl: './route-manager.component.scss',
})
export class RouteManagerComponent implements OnInit, OnDestroy {
  private routeService = inject(RouteService);

  // --- Estado de la lista de rutas ---
  routes: RouteData[] = [];
  selectedRoute: RouteData | null = null;
  selectedOptimization: OptimizationResult | null = null;
  private pollingInterval: ReturnType<typeof setInterval> | null = null;

  // --- Estado del formulario ---
  driverName = '';
  origin = '';
  destination = '';
  /** Lista dinámica de paradas intermedias (el usuario las añade/elimina) */
  intermediateStops: string[] = [];
  newStop = ''; // Campo de texto para la nueva parada a añadir
  isSubmitting = false;

  ngOnInit(): void {
    this.loadRoutes();
    this.pollingInterval = setInterval(() => this.loadRoutes(), 5000);
  }

  ngOnDestroy(): void {
    if (this.pollingInterval) clearInterval(this.pollingInterval);
  }

  loadRoutes(): void {
    this.routeService.getRoutes().subscribe(data => {
      this.routes = data.map(route => ({
        ...route,
        parsedOptimization: this.routeService.parseOptimization(route) ?? undefined,
      }));

      // Si la ruta seleccionada fue optimizada, actualizar el mapa automáticamente
      if (this.selectedRoute) {
        const updated = this.routes.find(r => r.id === this.selectedRoute!.id);
        if (updated?.parsedOptimization) {
          this.selectedOptimization = updated.parsedOptimization;
          this.selectedRoute = updated;
        }
      }
    });
  }

  // --- Gestión de paradas intermedias ---

  addStop(): void {
    const trimmed = this.newStop.trim();
    if (trimmed) {
      this.intermediateStops.push(trimmed);
      this.newStop = '';
    }
  }

  removeStop(index: number): void {
    this.intermediateStops.splice(index, 1);
  }

  onStopKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter') {
      event.preventDefault();
      this.addStop();
    }
  }

  // --- Envío del formulario ---

  onSubmit(): void {
    if (!this.driverName.trim() || !this.origin.trim() || !this.destination.trim()) return;
    this.isSubmitting = true;

    const newRoute: RouteData = {
      driverName: this.driverName.trim(),
      origin: this.origin.trim(),
      destination: this.destination.trim(),
      intermediateWaypointsJson: this.intermediateStops.length > 0
        ? JSON.stringify(this.intermediateStops)
        : '',
    };

    this.routeService.createRoute(newRoute).subscribe({
      next: () => {
        this.driverName = '';
        this.origin = '';
        this.destination = '';
        this.intermediateStops = [];
        this.newStop = '';
        this.isSubmitting = false;
        this.loadRoutes();
      },
      error: () => { this.isSubmitting = false; },
    });
  }

  // --- Selección de ruta para ver en el mapa ---

  selectRoute(route: RouteData): void {
    if (this.selectedRoute?.id === route.id) {
      // Deseleccionar si se hace clic en la misma
      this.selectedRoute = null;
      this.selectedOptimization = null;
    } else {
      this.selectedRoute = route;
      this.selectedOptimization = route.parsedOptimization ?? null;
    }
  }

  // --- Helpers de plantilla ---

  isOptimized(route: RouteData): boolean {
    return !!route.optimizedWaypointsJson;
  }

  getIntermediateStops(route: RouteData): string[] {
    if (!route.intermediateWaypointsJson) return [];
    try {
      return JSON.parse(route.intermediateWaypointsJson);
    } catch { return []; }
  }

  trackById(_index: number, route: RouteData): string {
    return route.id ?? _index.toString();
  }
}