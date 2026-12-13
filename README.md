# RestaurantOrdering

A web-based restaurant ordering system built with C#, ASP.NET Core Web API and Blazor WebAssembly. Guests can browse the menu and place orders without registration, while staff manage tables, menu items and incoming orders. SignalR keeps connected clients up to date in real time.

Developed as a semester project for the Modern Web Application Development in .NET course at Eötvös Loránd University (ELTE), Faculty of Informatics.

## Table of contents

- [Features](#features)
- [Architecture and technical concepts](#architecture-and-technical-concepts)
- [Getting started](#getting-started)

## Features

- Guest access using a unique table code, without registration.
- Categorized menu, shopping cart, item notes and order tracking.
- Staff authentication, table session management and menu editing.
- Order processing with status updates, rejection reasons and session totals.
- Real-time updates and waiter calls with staff acknowledgement.
- Menu filtering by allergens and dietary tags.

## Architecture and technical concepts

The solution is divided into five projects:

| Project | Responsibility |
| --- | --- |
| `RestaurantOrdering.Api` | REST API, business logic, authentication and SignalR hubs |
| `RestaurantOrdering.Blazor.WebAssembly` | Guest and staff interfaces, client-side services and state management |
| `RestaurantOrdering.DataAccess` | Entity Framework Core, SQLite, database migrations and seed data |
| `RestaurantOrdering.Shared` | Shared DTOs, enums and SignalR contracts |
| `RestaurantOrdering.Tests` | REST and SignalR integration tests and client-side unit tests |

The main technical concepts covered by the project are:

- REST API design using ASP.NET Core MVC and OpenAPI documentation.
- Component-based web development with Blazor WebAssembly.
- Relational data modelling and persistence with Entity Framework Core.
- ASP.NET Core Identity, JWT authentication and role-based authorization.
- Real-time client synchronization with SignalR.
- Dependency injection, server-side validation, concurrency control and automated testing with xUnit.

## Getting started

### Requirements

- .NET 10 SDK (10.0.405 or a later compatible .NET 10 SDK, as configured in `global.json`).
- A modern web browser.

### Run the application

Open a terminal in the solution directory and restore the dependencies:

```sh
dotnet restore
```

Trust the local HTTPS development certificate if necessary:

```sh
dotnet dev-certs https --trust
```

Configure a private JWT signing key using .NET user secrets. Replace the placeholder with your own randomly generated secret of at least 32 UTF-8 bytes:

```sh
dotnet user-secrets set "Jwt:Key" "<your-random-signing-key>" --project RestaurantOrdering.Api
```

Start the API in the first terminal:

```sh
dotnet run --project RestaurantOrdering.Api --launch-profile https
```

Start the Blazor client in a second terminal:

```sh
dotnet run --project RestaurantOrdering.Blazor.WebAssembly --launch-profile https
```

- Application: [https://localhost:7249](https://localhost:7249)
- Swagger UI: [https://localhost:7258/swagger](https://localhost:7258/swagger)

The SQLite database is created and migrated automatically. In the development environment, sample tables, menu items and staff accounts are added on initial startup.

### Demo accounts

| Email | Password |
| --- | --- |
| `staff1@restaurant.local` | `Restaurant123!` |
| `staff2@restaurant.local` | `Restaurant123!` |

These accounts are intended for local development and demonstration only. To try the guest interface, sign in as a staff member, open a table and use its access code on the guest page.

### Run tests

```sh
dotnet build -warnaserror
dotnet test --no-build
```

The integration tests use a separate temporary SQLite database and cover successful requests, invalid inputs, authorization, order processing, concurrent operations and SignalR notifications. The solution uses the `ELTE.FI.SARuleSet` package for static code analysis.