# ADR-0010: Order service runs in Docker, CLI on the host

- Status: Accepted
- Date: 2026-12-29

## Context
The service and the builder must be separate processes that talk over the network. The reviewer should be able to start the service without installing the .NET SDK. Interactive terminal input is awkward inside containers.

## Decision
- The order service runs in a Linux container built from a `Dockerfile`, started by `compose.yaml` (`docker compose up --build`). Its SQLite database and seed live on a named volume.
- The CLI runs on the host with `dotnet run --project src/WizPizza.Cli` and connects to `http://localhost:<port>`.
- Tests run on the host with `dotnet test`.
- Docker Desktop (WSL2 backend) is the container host on the development machine.

## Consequences
- Running the CLI requires the .NET 11 SDK on the host.
- The service is the same artifact whether run by compose or by hand, so the separation is visible.
