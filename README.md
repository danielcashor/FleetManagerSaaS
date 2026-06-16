# 🚚 FleetManager SaaS — Sistema de Gestión de Rutas GIS

<div align="center">

![Stack](https://img.shields.io/badge/Stack-Angular%2019%20%7C%20.NET%208%20%7C%20Python%20FastAPI-blue?style=for-the-badge)
![Maps](https://img.shields.io/badge/Maps-Leaflet%20%2B%20OSRM%20%2B%20OpenStreetMap-green?style=for-the-badge)
![DB](https://img.shields.io/badge/Database-PostgreSQL%20%2B%20Docker-336791?style=for-the-badge)
![License](https://img.shields.io/badge/License-MIT-yellow?style=for-the-badge)

**Plataforma profesional de optimización y visualización de rutas de reparto con mapas reales por carretera.**

[Ver demo](#-capturas) · [Arquitectura](#-arquitectura) · [Instalación](#-instalación-y-puesta-en-marcha)

</div>

---

## ✨ Características principales

- 🗺️ **Rutas reales por carretera** — integración con OSRM (Open Source Routing Machine) sobre datos de OpenStreetMap
- 📍 **Geocoding automático** — convierte nombres de ciudades/direcciones en coordenadas usando Nominatim (sin API key)
- 🛑 **Multi-parada dinámica** — añade un Origen, paradas intermedias ilimitadas y un Destino desde el formulario
- 🌑 **Mapa interactivo oscuro** — Leaflet con tiles CartoDB Dark Matter, polilínea con glow effect y marcadores de color
- 📄 **Exportación PDF** — hoja de ruta con paradas geocodificadas, coordenadas y distancia total calculada con Haversine
- 📱 **Diseño Mobile-First** — interfaz premium responsive pensada para la pantalla de un repartidor
- ⚡ **Procesamiento en background** — el Worker de .NET detecta rutas pendientes y las envía a Python automáticamente
- 🔐 **Autenticación JWT** — sistema de tokens para securizar la API

---

## 🏗️ Arquitectura

```
┌─────────────────────────────────────────────────────────────────┐
│                        CLIENTE (Browser)                         │
│              Angular 19 + Leaflet + Inter Font                   │
│         Panel de rutas │ Formulario multi-parada │ Mapa         │
└────────────────────────────┬────────────────────────────────────┘
                             │ HTTP (localhost:4200)
                             ▼
┌─────────────────────────────────────────────────────────────────┐
│                      BACKEND (.NET 8 Web API)                    │
│                      localhost:5164/api/                         │
│                                                                  │
│  RoutesController ──── GET /api/routes  (lista rutas)           │
│                    ──── POST /api/routes (crea ruta)             │
│                    ──── GET /api/routes/{id}/pdf                 │
│                                                                  │
│  RouteOptimizationWorker (BackgroundService)                     │
│    └── Cada 10s detecta rutas pendientes → llama a Python       │
│                                                                  │
│  ApplicationDbContext (EF Core + Npgsql)                        │
└──────────┬──────────────────────────┬───────────────────────────┘
           │                          │
           ▼                          ▼
┌──────────────────┐      ┌───────────────────────────────────────┐
│   PostgreSQL 16  │      │     MICROSERVICIO PYTHON (FastAPI)     │
│   Docker:5432    │      │          localhost:8000                │
│                  │      │                                        │
│  Tabla: Routes   │      │  POST /optimize                        │
│  Tabla: Vehicles │      │    1. Geocoding (Nominatim/OSM)        │
└──────────────────┘      │    2. Routing  (OSRM public API)       │
                          │    └── Devuelve waypoints + polyline   │
                          └───────────────────────────────────────┘
```

### Flujo completo de una ruta

```
Usuario escribe: "Madrid" → "Córdoba" → "Málaga"
        │
        ▼ Angular POST /api/routes
.NET guarda ruta en PostgreSQL (OptimizedWaypointsJson = "")
        │
        ▼ Worker detecta ruta pendiente (cada 10s)
Python /optimize recibe [{name:"Madrid"},{name:"Córdoba"},{name:"Málaga"}]
        │
        ├── Nominatim geocodifica cada ciudad → {lat, lon}
        └── OSRM calcula ruta real por carretera → polyline [lat,lon]×N
        │
.NET Worker guarda JSON completo en OptimizedWaypointsJson
        │
        ▼ Angular polling detecta actualización
Leaflet dibuja polilínea azul eléctrica con glow sobre mapa oscuro
```

---

## 🧰 Stack tecnológico

| Capa | Tecnología | Versión |
|------|-----------|---------|
| Frontend | Angular | 19.x |
| Mapas | Leaflet | 1.9.x |
| Estilos | SCSS (Dark Mode) + Google Font Inter | — |
| Backend | .NET / ASP.NET Core Web API | 8.0 |
| ORM | Entity Framework Core + Npgsql | 10.x |
| PDF | QuestPDF | Community |
| Auth | JWT Bearer | — |
| Microservicio | Python FastAPI + Uvicorn | 0.103 / 0.22 |
| Geocoding | Nominatim (OpenStreetMap) | Gratuito |
| Routing | OSRM Public API | Gratuito |
| Base de datos | PostgreSQL | 16-alpine |
| Contenedor BD | Docker / Docker Compose | — |

---

## 📋 Requisitos previos

Asegúrate de tener instalado:

- [Node.js](https://nodejs.org/) `≥ 18.x` + npm
- [.NET SDK](https://dotnet.microsoft.com/download) `8.0`
- [Python](https://www.python.org/downloads/) `3.7+`
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (para PostgreSQL)
- [dotnet-ef](https://learn.microsoft.com/ef/core/cli/dotnet) (herramienta de migraciones)

```bash
# Instalar dotnet-ef globalmente (si no lo tienes)
dotnet tool install --global dotnet-ef
```

---

## 🚀 Instalación y puesta en marcha

### 1️⃣ Clonar el repositorio

```bash
git clone https://github.com/danielcashor/FleetManagerSaaS.git
cd FleetManagerSaaS
```

### 2️⃣ Arrancar la base de datos (Docker)

```bash
docker compose up -d postgres-db
```

Esto levanta PostgreSQL 16 en `localhost:5432` con:
- **Usuario:** `admin`
- **Contraseña:** `adminpassword`
- **Base de datos:** `FleetManagerDb`

### 3️⃣ Aplicar migraciones de la base de datos

```bash
dotnet ef database update \
  --project FleetManager.Infrastructure \
  --startup-project FleetManager.Api
```

### 4️⃣ Configurar el microservicio Python

```bash
cd FleetManager.Optimizer

# Crear entorno virtual
python -m venv venv

# Activar entorno virtual
# Windows (PowerShell):
.\venv\Scripts\Activate.ps1
# Windows (CMD):
.\venv\Scripts\activate.bat
# Linux/Mac:
source venv/bin/activate

# Instalar dependencias
pip install -r requirements.txt
```

### 5️⃣ Instalar dependencias de Angular

```bash
cd fleet-manager-frontend
npm install
```

---

## ▶️ Ejecución (3 terminales en paralelo)

Abre **3 terminales** y ejecuta cada servicio:

**Terminal 1 — Python (Microservicio GIS)**
```bash
cd FleetManager.Optimizer
.\venv\Scripts\python.exe -m uvicorn main:app --reload --port 8000
# Linux/Mac: uvicorn main:app --reload --port 8000
```

**Terminal 2 — .NET (API Backend)**
```bash
cd FleetManager.Api
dotnet run
# La API queda disponible en http://localhost:5164
# Swagger UI: http://localhost:5164/swagger
```

**Terminal 3 — Angular (Frontend)**
```bash
cd fleet-manager-frontend
npx ng serve
# App disponible en http://localhost:4200
```

---

## 🎮 Cómo usar la aplicación

1. Abre `http://localhost:4200` en tu navegador
2. En el panel izquierdo, rellena el formulario:
   - **Conductor:** nombre del repartidor
   - **Origen:** ciudad o dirección de salida (ej. `Madrid, España`)
   - **Paradas intermedias:** añade paradas con el botón `+` o pulsando `Enter`
   - **Destino:** ciudad o dirección final (ej. `Málaga, España`)
3. Pulsa **"🗺️ Calcular Ruta Real"**
4. La ruta aparece en el historial con estado **⏳ Procesando…** (indicador pulsante naranja)
5. En ~10 segundos el Worker de .NET procesa la ruta con Python → el estado cambia a **✅ Optimizada**
6. Haz clic en **"🗺️ Ver en mapa"** → el mapa oscuro muestra la ruta real por carretera
7. Opcionalmente descarga la **📄 Hoja de Ruta en PDF** con coordenadas y distancia total

---

## 📁 Estructura del proyecto

```
FleetManagerSaaS/
│
├── docker-compose.yml                    # PostgreSQL 16 en Docker
│
├── FleetManager.Api/                     # ASP.NET Core Web API
│   ├── Controllers/
│   │   ├── AuthController.cs            # Login JWT
│   │   ├── RoutesController.cs          # CRUD rutas + export PDF
│   │   └── VehiclesController.cs        # CRUD vehículos
│   └── Program.cs                       # Config: CORS, JWT, Worker, EF Core
│
├── FleetManager.Domain/                  # Entidades de dominio
│   └── Entities/
│       ├── Route.cs                     # Modelo de ruta con campos GIS
│       └── Vehicle.cs
│
├── FleetManager.Infrastructure/          # Persistencia e infraestructura
│   ├── BackgroundServices/
│   │   └── RouteOptimizationWorker.cs  # Worker: detecta rutas → llama Python
│   ├── Migrations/                      # EF Core migrations
│   └── Persistence/
│       └── ApplicationDbContext.cs
│
├── FleetManager.Optimizer/               # 🐍 Microservicio Python (GIS)
│   ├── main.py                          # FastAPI: geocoding + OSRM routing
│   └── requirements.txt
│
└── fleet-manager-frontend/               # 🅰️ Angular 19 App
    └── src/app/
        ├── components/
        │   ├── route-manager/           # Panel principal + formulario + lista
        │   └── map-view/               # Componente Leaflet (mapa interactivo)
        └── services/
            └── route.service.ts        # HTTP client + interfaces GIS
```

---

## 🔑 Variables de configuración

### Backend (`FleetManager.Api/appsettings.Development.json`)

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=FleetManagerDb;Username=admin;Password=adminpassword"
  },
  "Jwt": {
    "Secret": "TuClaveSecretaMuyLarga",
    "Issuer": "FleetManagerBackend",
    "Audience": "FleetManagerFrontend"
  }
}
```

### Frontend (`fleet-manager-frontend/src/app/services/route.service.ts`)

```typescript
private apiUrl = 'http://localhost:5164/api/routes'; // Puerto de .NET
```

---

## 🌐 APIs externas utilizadas (gratuitas, sin API key)

| Servicio | URL | Uso |
|---------|-----|-----|
| **Nominatim** | `nominatim.openstreetmap.org` | Geocoding: texto → coordenadas lat/lon |
| **OSRM** | `router.project-osrm.org` | Routing: calcula ruta real por carretera |
| **CartoDB** | `basemaps.cartocdn.com` | Tile layer oscuro para el mapa Leaflet |

> ⚠️ **Nota sobre el OSRM público:** El servidor público de OSRM tiene limitaciones de carga. Para rutas muy largas (>1000km) puede tardar varios segundos o devolver timeout. En producción se recomienda desplegar una instancia propia de OSRM.

---

## 📄 Licencia

Este proyecto está bajo la licencia **MIT** — puedes usarlo, modificarlo y distribuirlo libremente.

---

<div align="center">
Desarrollado con ❤️ usando herramientas Open Source
</div>
