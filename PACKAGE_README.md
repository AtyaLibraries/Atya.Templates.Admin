# Atya Admin App Template (preview)

**This is a preview.** The template and the [Atya.Admin](https://github.com/AtyaLibraries/Atya.Admin) packages it uses can change between preview versions.

`dotnet new atya-admin` creates an ASP.NET Core 10 admin app: sign-in, users, roles, settings, audit log, email and a system page from the Atya.Admin packages, on PostgreSQL, plus a sample module with its own tables and pages declared in C#. No Node.js is needed.

```powershell
dotnet new install Atya.Templates.Admin::0.1.0-preview.1
```

```powershell
dotnet new atya-admin -n MyApp
```

Then follow the new app's `README.md`: store the connection string and the first administrator in user secrets, `dotnet run --project MyApp`, and open `/admin/`.

| Option | Default | Meaning |
|---|---|---|
| `--tests` | `true` | Adds a test project: xUnit v3 with PostgreSQL in Docker |
| `--atya-admin-version` | `0.1.0-preview.1` | The version of the `Atya.Admin.*` packages |
| `--skip-restore` | `false` | Do not restore after creating |

You need the .NET 10 SDK and PostgreSQL. MIT licence.
