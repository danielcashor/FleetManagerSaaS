import { Component } from '@angular/core';
import { VehicleListComponent } from './components/vehicle-list/vehicle-list.component';
import { RouteManagerComponent } from './components/route-manager/route-manager.component'; // <-- AÑADIR

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [VehicleListComponent, RouteManagerComponent], // <-- AÑADIR AQUÍ
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss'
})
export class AppComponent { }