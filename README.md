# approvals-api

[![CI](https://github.com/mujtaba91/approvals-api/actions/workflows/ci.yml/badge.svg)](https://github.com/mujtaba91/approvals-api/actions/workflows/ci.yml)

A REST API for internal request approvals, written in C# with ASP.NET Core 10, EF Core and SQL Server.

An employee submits a request, their department manager approves it, and an admin gives the final approval. The core rule: **a request only moves forward through the allowed steps, and every step leaves an audit entry, saved together with the change or not at all.**

## Run it

Needs Docker.

```sh
cp .env.example .env
```

Set these values in `.env`:

- `MSSQL_SA_PASSWORD`: at least 8 characters, with upper case, lower case and digits (a SQL Server rule).
- `JWT_KEY`: at least 32 characters.
- `SEED_PASSWORD`: the password for the three demo users.

Then start it:

```sh
docker compose up --build
```

This starts SQL Server, applies the migrations and adds the demo users. Swagger is at <http://localhost:8080/swagger>.

| Demo user                  | Role     | Department  |
| -------------------------- | -------- | ----------- |
| `employee@approvals.local` | Employee | Engineering |
| `manager@approvals.local`  | Manager  | Engineering |
| `admin@approvals.local`    | Admin    | none        |

To try it, call `POST /auth/login`, copy the `token` and paste it into Swagger's **Authorize** box.

`docker compose down` stops everything; add `-v` to delete the database too.

## Approval flow

```mermaid
stateDiagram-v2
    [*] --> PendingManager: employee submits
    [*] --> PendingAdmin: manager submits
    PendingManager --> PendingAdmin: manager approves
    PendingManager --> Rejected: manager rejects
    PendingAdmin --> Approved: admin approves
    PendingAdmin --> Rejected: admin rejects
    Approved --> [*]
    Rejected --> [*]
```

## Who can do what

|                     | Employee     | Manager                          | Admin          |
| ------------------- | ------------ | -------------------------------- | -------------- |
| Sees                | Own requests | Their department's requests      | All requests   |
| Submits             | Yes          | Yes, skips the manager step      | No             |
| Approves or rejects | No           | `PendingManager`, own department | `PendingAdmin` |

## Endpoints

| Endpoint                          | What it does                                                            |
| --------------------------------- | ----------------------------------------------------------------------- |
| `POST /auth/login`                | Returns a JWT access token                                              |
| `POST /requests`                  | Submits a request                                                       |
| `GET /requests`                   | Lists visible requests, newest first (`?page=`, `?pageSize=` up to 100) |
| `GET /requests/{id}`              | Gets one request                                                        |
| `POST /requests/{id}/approve`     | Approves the current step                                               |
| `POST /requests/{id}/reject`      | Rejects, with a required reason                                         |
| `GET /requests/{id}/audit`        | Shows who did what, and when                                            |
| `GET /reports/requests-by-status` | Counts visible requests per status                                      |

Errors use the standard ProblemDetails format (RFC 7807). Unexpected errors are logged and answered with a generic 500.

## Code layout

The code is organised by feature (`Auth`, `Requests`, `Audit`, `Reports`, `Users`, `Departments`), each folder holding what that feature needs.

- `Features/`: controllers, request and response types, entities and rules.
- `Common/`: JWT options, error handling and paging.
- `Data/`: the `DbContext`, table configurations, migrations and demo users.

## Design decisions

The project is kept simple on purpose. Login returns a stateless JWT, with no cookies or sessions. Each user has one of three fixed roles, so there are no permission tables (RBAC or ABAC).

### Two people acting on the same request

Each request has a `rowversion` that changes on every update. If two people approve at the same moment, the second save sees that the version has changed and gets a 409, so a request is never approved twice. I chose this over a row lock because clashes are rare and nobody has to wait. The cost is that the second person must reload and try again.

### The audit entry is saved with the change

The status change and its audit entry are saved in one transaction. If one fails, both are rolled back and nothing is saved. With two separate saves, a crash in between could leave an approved request with no record of who approved it.

### Hidden requests return 404, not 403

A hidden request returns 404 so the caller can't tell that it exists. A 403 would confirm that the request is there and only the permission is missing.

### Role and department are read from the database

Only the user id is trusted from the token for deciding what a user can see and approve; the role and department come from the database. A token lives for 60 minutes by default, so if a manager moved to another department, a department stored in it would be out of date and they could still see the old department's requests. The cost is one extra query per request. `[Authorize(Roles = ...)]` still checks the role in the token first, as an early filter.

### Controllers use the DbContext directly

EF Core already gives us queries and saving without hand-written SQL, so a repository on top would repeat it. The cost is that controllers contain query code. If several places needed the same queries, I would move them into a store layer.

### `PasswordHasher<T>` without ASP.NET Identity

Passwords are stored as salted hashes, so someone who steals the database can't read the original passwords. ASP.NET Identity would add its own tables and account features that this project doesn't need, so I only use its password hasher.

### Migrations run at startup only in Development

In development there is one copy of the API, so migrating at startup is safe and convenient. In production there can be many copies, and they would all try to migrate the same database when they start. There, migrations should run once, as a deploy step outside the API.

## Tests

```sh
dotnet test
```

Needs the .NET 10 SDK and Docker. The integration tests call the real API against SQL Server in a container (Testcontainers). They cover:

- **The full flow:** employee, manager, admin, and the exact audit entries.
- **Order:** an admin can't skip the manager, and a closed request can't be approved again.
- **Reach:** a manager from another department gets 404, and an employee can't approve.
- **Concurrency:** two approvals at once give one 200 and one 409, and an outdated save is refused without leaving an audit entry.
- **Reports:** each role counts only the requests it can see.

## Left out on purpose

- **Refresh tokens:** shown in [ticketing-api](https://github.com/mujtaba91/ticketing-api).
- **User and department management:** demo data covers what the approval flow needs.
- **CSV/Excel export:** postponed to put the time into the approval rules and their tests. The report returns JSON counts for now.
- **Cancelling a request:** it would add another state without showing anything new.
- **Notifications and file attachments:** not part of the approval rules.
- **Hosting:** the project runs locally with Docker.
