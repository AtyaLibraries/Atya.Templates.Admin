# MyApp

An admin app for ASP.NET Core 10 on the [Atya.Admin](https://github.com/AtyaLibraries/Atya.Admin) packages, version `0.1.0-preview.1` (a preview: APIs can change between versions).

| Folder | Contents |
|---|---|
| `MyApp` | The web app: the six platform modules and the sample module `Projects` |
| `MyApp.Tests` | Tests against PostgreSQL (only when created with `--tests true`, the default) |

## First run

You need the .NET 10 SDK and a PostgreSQL server. Store the secrets outside the repository, from this folder:

```powershell
dotnet user-secrets set "ConnectionStrings:Admin" "Host=localhost;Port=5432;Database=myapp;Username=...;Password=..." --project MyApp
```

```powershell
dotnet user-secrets set "Admin:Bootstrap:Email" "admin@example.com" --project MyApp
```

```powershell
dotnet user-secrets set "Admin:Bootstrap:Password" "<at least 12 characters>" --project MyApp
```

```powershell
dotnet run --project MyApp
```

Open <http://localhost:5180/admin/> and sign in with the bootstrap administrator. In Development the app creates the database (the user needs `CREATEDB`) and every schema. The administrator is created only when the user table is empty. Without `Admin:Email:Smtp:Host`, emails are not sent.

## Your own modules

`MyApp/Projects` is a whole module: an entity, a DbContext with its own schema, permissions, a navigation item, list, detail and form pages declared in C#, and the endpoints they call. Change it or copy it. To remove it, delete the folder, its `using` and `.AddModule<ProjectsModule>()` line in `Program.cs`, and `ProjectTests.cs` if you have tests. The [platform README](https://github.com/AtyaLibraries/Atya.Admin#readme) describes everything a module can do.

After changing a model:

```powershell
dotnet tool restore
```

```powershell
dotnet ef migrations add <Name> --project MyApp --context ProjectsDbContext --output-dir Projects/Migrations
```

## Tests

The tests start PostgreSQL with Testcontainers, so they need Docker, and are skipped without it (in CI they fail instead). To use a server you already have, set `TEST_POSTGRES` to its connection string without a database; the tests leave their `test_*` databases behind.

```powershell
dotnet test
```

## Production

The app does not migrate the database outside Development. It writes the SQL itself, one file per schema, without connecting to a database:

```powershell
dotnet publish MyApp -c Release -o publish
```

```powershell
dotnet publish/MyApp.dll atya-admin sql --output ./sql
```

Apply `identity.sql` first, then the other files (`profile`, `settings`, `audit`, `email`, `projects`), as the database owner. Then read the [deployment guide](https://github.com/AtyaLibraries/Atya.Admin/blob/main/docs/deployment.md): HTTPS, `Admin:PublicBaseUrl`, encryption keys, reverse proxies, database user rights and two-factor sign-in. Secrets go in environment variables (`ConnectionStrings__Admin`) or a secret store.

## Docker

From this folder:

```powershell
docker build -f MyApp/Dockerfile -t myapp .
```

```powershell
docker run --rm -p 8080:8080 -e ConnectionStrings__Admin="Host=db;Database=myapp;Username=...;Password=..." myapp
```

The container runs in Production, so apply the SQL first; `/health/ready` reports Unhealthy and names the schema while one is missing. The first start also needs `Admin__Bootstrap__Email` and `Admin__Bootstrap__Password`. In Production the app redirects to HTTPS and the sign-in cookie is only safe over HTTPS, so put the container behind a TLS proxy and configure `Admin:ForwardedHeaders` (see the deployment guide).
