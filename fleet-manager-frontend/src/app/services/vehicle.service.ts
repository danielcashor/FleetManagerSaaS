import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

// Tipado estricto para mantener la seguridad que traemos desde C#
export interface Vehicle {
  id?: string;
  plate: string;
  model: string;
  maxLoadCapacity: number;
  isActive: boolean;
}

@Injectable({
  providedIn: 'root'
})
export class VehicleService {
  // Inyección de dependencias moderna de Angular (sin usar el constructor)
  private http = inject(HttpClient);
  private apiUrl = 'http://localhost:5164/api/vehicles'; // <-- REVISA TU PUERTO DE .NET AQUÍ

  getVehicles(): Observable<Vehicle[]> {
    return this.http.get<Vehicle[]>(this.apiUrl);
  }

  createVehicle(vehicle: Vehicle): Observable<Vehicle> {
    return this.http.post<Vehicle>(this.apiUrl, vehicle);
  }
}