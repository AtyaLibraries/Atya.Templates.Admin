# Atya Admin App Template

`Atya.Templates.Admin` is the source repository of the `atya-admin` .NET template: a new ASP.NET Core 10 admin app on the [Atya.Admin](https://github.com/AtyaLibraries/Atya.Admin) packages.

> **Preview.** The first version is `0.1.0-preview.1`. Atya.Admin and this template can change between previews. Neither is on nuget.org yet; until then see [Use a local feed](#use-a-local-feed).

## Create an app

```powershell
dotnet new install Atya.Templates.Admin::0.1.0-preview.1
```

```powershell
dotnet new atya-admin -n MyApp
```

Then follow the `README.md` of the new app: user secrets, first run, SQL for production, Docker.

| Option | Default | Meaning |
|---|---|---|
| `--tests` | `true` | Adds `MyApp.Tests`: xUnit v3 tests against PostgreSQL (Testcontainers) |
| `--atya-admin-version` | `0.1.0-preview.1` | The version of the `Atya.Admin.*` packages |
| `--skip-restore` | `false` | Do not restore after creating |

The app has the six platform modules (SystemInfo, Users, Access, Settings, Audit, Email), a sample module `Projects` with its own schema, migration, permissions, navigation and declared list, detail and form pages, a Dockerfile, central package management and the `dotnet-ef` tool.

## Use a local feed

From this repository, with `Atya.Admin` cloned next to it (adjust the paths if not; packing needs Node.js):

```powershell
pwsh ../../Atya.Admin/scripts/pack-local.ps1 -Version 1
```

```powershell
dotnet pack Atya.Templates.Admin.csproj -o artifacts/packages
```

```powershell
dotnet new install (Get-Item artifacts/packages/Atya.Templates.Admin.*.nupkg)
```

```powershell
dotnet new atya-admin -n MyApp --atya-admin-version 0.0.0-local.1 --skip-restore
```

Then add the feed folder to the app's `nuget.config` (`<add key="atya-local" value="..." />`) before `dotnet restore`.

## Layout

| Path | Contents |
|---|---|
| `templates/atya-admin` | The generated app, with `.template.config`. `MyApp` is replaced by the app name (characters C# does not accept, such as `-`, become `_`) |
| `Atya.Templates.Admin.csproj` | The content-only template package |
| `template-smoke-test.ps1` | Packs, installs, creates apps and checks them |

## Verify changes

```powershell
./template-smoke-test.ps1 -PackageSource ../../Atya.Admin/artifacts/packages -AtyaAdminVersion 0.0.0-local.1
```

It packs the way the central publisher does, creates apps with and without tests (one with a hyphen and a dot in its name), and for each restores, builds with warnings as errors, checks that the sample migration matches the model and runs `atya-admin sql`. The generated tests run when Docker has Linux containers or `TEST_POSTGRES` names a server; otherwise they are only built.

Without `-PackageSource` it uses nuget.org, and skips the build with a message while the Atya.Admin version is not published there. CI does the same: the `smoke-test` job is skipped until then.

To change the sample module's entity, create an app, add the migration there with `dotnet ef` and copy `Projects/Migrations` back.

A new Atya.Admin version means changing `defaultValue` and `replaces` in `template.json`, `AtyaAdminVersion` in `Directory.Packages.props`, and the version in the READMEs and `CHANGELOG.md`.

## Release

The template is released by the central publisher [`AtyaLibraries/publisher`](https://github.com/AtyaLibraries/publisher), as a content-only package (`symbols: none`). Release the eight Atya.Admin packages of the pinned version first, then push an annotated `v<SemVer>` tag on `main` and run:

```powershell
gh workflow run publish.yml --repo AtyaLibraries/publisher -f repository=AtyaLibraries/Atya.Templates.Admin -f ref=v0.1.0-preview.1 -f solution=Atya.Templates.Admin.csproj -f package_project=Atya.Templates.Admin.csproj
```

The publisher accepts the package only once the platform policy lists it, and reads public repositories only.

## License

MIT, see [LICENSE](LICENSE).
