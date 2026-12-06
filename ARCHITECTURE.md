# Architecture

The current architecture is a modular monolith.

```mermaid
flowchart LR
  Web[Razor Pages and API Controllers] --> App[Application services]
  App --> Providers[AI and publishing providers]
  App --> Storage[Private media storage]
  App --> Data[EF Core and SQL Server]
  Web --> Identity[ASP.NET Identity]
```

`Pages/` contains the browser interface, `Controllers/` contains media and provider-facing APIs, `Services/` contains workflow and integration logic, `Data/` contains EF Core and migrations, and `Models/` contains persisted and request models.

The target remains a modular monolith. Provider-specific code belongs in infrastructure-facing services; product workflow code must not require a particular vendor.
