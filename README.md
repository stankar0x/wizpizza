# WizPizza

A pizza order builder and an order service, built as the take-home exercise "Pizza-Driven Development".

- **Order service:** ASP.NET Core API in Docker. Prices orders, stores them in SQLite, and manages their lifecycle.
- **Order builder:** interactive command-line app on your machine. Shows the total from the service after every change.

Design, decisions and assumptions:
- Build plan and requirements: [docs/PLAN.md](docs/PLAN.md)
- Architecture decisions: [docs/adrs](docs/adrs/README.md)
- Rules for AI agents: [AGENTS.md](AGENTS.md)

## Prerequisites
- .NET 11 SDK (`dotnet --version` prints 11.x)
- Docker Desktop, running (`docker info` prints a Server section)
- git

## Run it
```
docker compose up --build        # terminal 1: order service on http://localhost:8080
dotnet run --project src/WizPizza.Cli   # terminal 2: order builder
```

## Run the tests
```
dotnet test
```

## Run and test it manually
_This section is written for someone who has never seen the project. Each step gives the exact command and the result to expect. Sections are filled in as each task is built; task 9 walks through the whole thing from a fresh clone._

1. **Check prerequisites.** Run the three commands under Prerequisites. Each should print a version or a Server section.
2. **Start the service.** Run `docker compose up --build` and leave it running. In a second terminal, run `curl http://localhost:8080/menu`. Expect JSON starting with `{"sizes":[{"code":"small","name":"Small","price":5.00},...`.
3. **Start the order builder.** In the second terminal, run `dotnet run --project src/WizPizza.Cli`, then type `menu`. Expect:
   ```
   Sizes:
     Small    $5.00
     Medium   $7.00
     Large    $12.00
   Toppings:
     Pepperoni (basic, double allowed)
     ...
   ```
   Type `quit` to exit.
4. **Stop the service.** In the first terminal press `Ctrl+C`, then run `docker compose down`. The menu data stays on the `wizpizza-data` volume.

_Steps 4 onward (build an order, pricing checks, invalid input, lifecycle, failure cases, reset) are added by tasks 1 to 8._

## Assumptions
_Filled in as decisions are made. See the ADRs for detail._

## Design write-up
_Written in task 9._

## Cut list
_Written in task 9._

## AI usage
_Written in task 9._
