import { Component, OnInit, inject } from '@angular/core';
import { VehicleService, Vehicle } from '../../services/vehicle.service';

@Component({
  selector: 'app-vehicle-list',
  standalone: true,
  imports: [], // No necesitamos módulos externos para el control flow moderno
  templateUrl: './vehicle-list.component.html',
  styleUrl: './vehicle-list.component.scss'
})
export class VehicleListComponent implements OnInit {
  // Inyectamos nuestro servicio
  private vehicleService = inject(VehicleService);

  // Array donde guardaremos los vehículos que vengan de la base de datos
  vehicles: Vehicle[] = [];
  errorMessage: string = '';

  ngOnInit(): void {
    this.loadVehicles();
  }

  loadVehicles(): void {
    this.vehicleService.getVehicles().subscribe({
      next: (data) => {
        this.vehicles = data;
      },
      error: (err) => {
        this.errorMessage = 'No se pudo conectar con el backend. ¿Está la API encendida?';
        console.error(err);
      }
    });
  }
}