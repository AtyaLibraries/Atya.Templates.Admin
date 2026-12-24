#!/usr/bin/env pwsh
<#
.SYNOPSIS
  Packs the template the way the central publisher does, installs it into a temporary hive, creates apps and
  checks them: files and names, a build with warnings as errors, the EF Core model and the SQL scripts.
.PARAMETER PackageSource
  A folder with Atya.Admin packages, for versions that are not on nuget.org. Needs -AtyaAdminVersion.
.PARAMETER AtyaAdminVersion
  The Atya.Admin version the generated apps reference. Defaults to the template's default.
.PARAMETER ValidateOnly
  Only checks the package and the generated files; restores nothing for the generated apps. In GitHub Actions
  it also writes the output "published": whether the Atya.Admin version is on nuget.org.
.EXAMPLE
  pwsh ../../Atya.Admin/scripts/pack-local.ps1 -Version 1
  ./template-smoke-test.ps1 -PackageSource ../../Atya.Admin/artifacts/packages -AtyaAdminVersion 0.0.0-local.1
#>
[CmdletBinding()]
param(
    [string]$PackageSource,
    [string]$AtyaAdminVersion,
    [switch]$ValidateOnly,
    [switch]$KeepOutput
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if ($PackageSource) {
    if (-not $AtyaAdminVersion) { throw '-PackageSource needs -AtyaAdminVersion.' }
    $PackageSource = (Resolve-Path -LiteralPath $PackageSource).Path
}

$root = $PSScriptRoot
$project = Join-Path $root 'Atya.Templates.Admin.csproj'
$templateConfig = Get-Content -Raw (Join-Path $root 'templates/atya-admin/.template.config/template.json') | ConvertFrom-Json
$defaultVersion = $templateConfig.symbols.atyaAdminVersion.defaultValue
$version = if ($AtyaAdminVersion) { $AtyaAdminVersion } else { $defaultVersion }

$modules = 'AspNetCore', 'Ui', 'Users', 'Access', 'Settings', 'Audit', 'Email', 'SystemInfo'
$schemas = 'identity', 'profile', 'settings', 'audit', 'email', 'projects'

$scratch = Join-Path ([System.IO.Path]::GetTempPath()) "atya-admin-smoke-$([guid]::NewGuid().ToString('N').Substring(0, 8))"
$hive = Join-Path $scratch 'hive'

function Invoke-Dotnet {
    & dotnet @args | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($args -join ' ') failed with exit code $LASTEXITCODE." }
}

function Assert-True([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

# Whether all eight packages of this version are on nuget.org.
function Test-Published([string]$PackageVersion) {
    foreach ($module in $modules) {
        $id = "atya.admin.$($module.ToLowerInvariant())"
        $response = Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/$id/index.json" -SkipHttpErrorCheck
        if ($response.StatusCode -eq 404) { return $false }
        if ($response.StatusCode -ne 200) { throw "nuget.org answered $($response.StatusCode) for $id." }
        if (($response.Content | ConvertFrom-Json).versions -notcontains $PackageVersion.ToLowerInvariant()) { return $false }
    }
    return $true
}

function New-App([string]$Name, [bool]$Tests, [string]$PackageVersion) {
    $output = Join-Path $scratch "apps/$Name-$([guid]::NewGuid().ToString('N').Substring(0, 4))"
    $arguments = @('new', 'atya-admin', '--name', $Name, '--output', $output, '--tests', "$Tests".ToLowerInvariant(),
        '--skip-restore', '--no-update-check', '--debug:custom-hive', $hive)
    if ($PackageVersion) { $arguments += '--atya-admin-version', $PackageVersion }
    Invoke-Dotnet @arguments
    return $output
}

# The name of folders, files and namespaces: the template replaces what C# does not accept, such as a hyphen.
function Get-SafeName([string]$Name) { $Name -replace '-', '_' }

function Assert-GeneratedApp([string]$Path, [string]$Name, [bool]$Tests, [string]$PackageVersion) {
    $Name = Get-SafeName $Name
    $expected = @(
        "$Name.slnx", 'Directory.Build.props', 'Directory.Packages.props', 'global.json', 'nuget.config', 'README.md',
        '.gitignore', '.dockerignore', '.editorconfig', 'dotnet-tools.json',
        "$Name/$Name.csproj", "$Name/Program.cs", "$Name/appsettings.json", "$Name/Properties/launchSettings.json",
        "$Name/Dockerfile", "$Name/Projects/ProjectsModule.cs", "$Name/Projects/Migrations/ProjectsDbContextModelSnapshot.cs")
    if ($Tests) { $expected += "$Name.Tests/$Name.Tests.csproj", "$Name.Tests/AppFixture.cs" }

    $missing = @($expected | Where-Object { -not (Test-Path -LiteralPath (Join-Path $Path $_)) })
    Assert-True ($missing.Count -eq 0) "Missing files: $($missing -join ', ')"
    Assert-True ($Tests -or -not (Test-Path -LiteralPath (Join-Path $Path "$Name.Tests"))) 'The test project was created with --tests false.'
    Assert-True (-not (Test-Path -LiteralPath (Join-Path $Path '.template.config'))) '.template.config was copied into the app.'

    $files = @(Get-ChildItem -LiteralPath $Path -Recurse -File -Force)
    $leftovers = @($files | Select-String -Pattern 'MyApp|myapp|9F0C3B1A-5D2E-4C77-9B8A-6E1F2D3C4B5A|#if|#endif')
    Assert-True ($leftovers.Count -eq 0) "Template tokens remain:`n$($leftovers -join "`n")"

    $solution = Get-Content -Raw (Join-Path $Path "$Name.slnx")
    Assert-True ($solution.Contains("$Name.Tests") -eq $Tests) 'The solution and --tests disagree.'
    $packages = Get-Content -Raw (Join-Path $Path 'Directory.Packages.props')
    Assert-True ($packages.Contains("<AtyaAdminVersion>$PackageVersion</AtyaAdminVersion>")) "Directory.Packages.props does not pin $PackageVersion."
    Assert-True ($packages.Contains('xunit.v3') -eq $Tests) 'The test packages and --tests disagree.'

    $program = Get-Content -Raw (Join-Path $Path "$Name/Program.cs")
    Assert-True ($program.Contains("using $Name.Projects;")) "Program.cs does not use the namespace $Name."
    Assert-True ($program.TrimEnd() -match 'await app\.RunAtyaAdminAsync\(\);[^\n]*$') 'Program.cs does not end with RunAtyaAdminAsync.'
    foreach ($module in 'SystemInfo', 'Users', 'Access', 'Settings', 'Audit', 'Email', 'Projects') {
        Assert-True ($program.Contains("AddModule<${module}Module>()")) "Program.cs does not register $module."
    }

    $dockerfile = Get-Content -Raw (Join-Path $Path "$Name/Dockerfile")
    Assert-True ($dockerfile.Contains("$Name/$Name.csproj") -and $dockerfile.Contains("`"$Name.dll`"")) 'The Dockerfile has wrong paths.'
    $settings = Get-Content -Raw (Join-Path $Path "$Name/appsettings.json")
    Assert-True ($settings -notmatch 'ConnectionStrings|Password') 'appsettings.json must not hold secrets.'
}

function Set-LocalFeed([string]$Path) {
    $feed = [System.Security.SecurityElement]::Escape($PackageSource)
    Set-Content -LiteralPath (Join-Path $Path 'nuget.config') -Value @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="atya-local" value="$feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="atya-local"><package pattern="Atya.Admin.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
"@
}

function Test-DockerForLinux {
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) { return $false }
    $os = & docker info --format '{{.OSType}}' 2>$null
    return $LASTEXITCODE -eq 0 -and $os -eq 'linux'
}

function Test-App([string]$Path, [string]$Name, [bool]$Tests) {
    $Name = Get-SafeName $Name
    Push-Location -LiteralPath $Path
    try {
        if ($PackageSource) { Set-LocalFeed $Path }
        Invoke-Dotnet restore "$Name.slnx"
        Invoke-Dotnet build "$Name.slnx" -c Release --no-restore -warnaserror

        # The committed migration must match the entity.
        Invoke-Dotnet tool restore
        Invoke-Dotnet ef migrations has-pending-model-changes --project $Name --context ProjectsDbContext --configuration Release --no-build

        Invoke-Dotnet publish "$Name/$Name.csproj" -c Release --no-restore -o publish
        Invoke-Dotnet "publish/$Name.dll" atya-admin sql --output ./sql
        $written = @(Get-ChildItem sql -Filter *.sql | ForEach-Object BaseName | Sort-Object)
        Assert-True (($written -join ',') -eq (($schemas | Sort-Object) -join ',')) "Unexpected SQL files: $($written -join ', ')"
        foreach ($schema in $schemas) {
            $sql = Get-Content -Raw "sql/$schema.sql"
            Assert-True ($sql.Contains("$schema.__ef_migrations_history")) "$schema.sql has no migrations history table."
        }
        Assert-True ((Get-Content -Raw sql/projects.sql).Contains('CREATE TABLE projects.projects')) 'projects.sql does not create the table.'

        if ($Tests) {
            if ($env:TEST_POSTGRES -or (Test-DockerForLinux)) {
                Invoke-Dotnet test --solution "$Name.slnx" -c Release --no-build
            }
            else {
                Write-Warning 'No Docker with Linux containers and no TEST_POSTGRES: the generated tests were built, not run.'
            }
        }
    }
    finally { Pop-Location }
}

$environment = @{}
foreach ($variable in 'NUGET_PACKAGES', 'DOTNET_CLI_HOME') { $environment[$variable] = [Environment]::GetEnvironmentVariable($variable) }

try {
    New-Item -ItemType Directory -Path $scratch | Out-Null
    Push-Location -LiteralPath $root
    try {
        # The publisher's own steps: locked restore, build, pack without building.
        $packArguments = '-p:Version=0.0.0-smoke', '-p:PackageVersion=0.0.0-smoke', '-p:MinVerVersionOverride=0.0.0-smoke'
        Invoke-Dotnet restore $project --locked-mode '-p:RestoreLockedMode=true'
        Invoke-Dotnet build $project -c Release --no-restore @packArguments
        Invoke-Dotnet pack $project -c Release --no-build -o (Join-Path $scratch 'package') '-p:EnablePackageValidation=true' @packArguments
    }
    finally { Pop-Location }

    $nupkg = Join-Path $scratch 'package/Atya.Templates.Admin.0.0.0-smoke.nupkg'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::OpenRead($nupkg)
    try {
        $entries = @($zip.Entries | ForEach-Object FullName)
        $reader = [System.IO.StreamReader]::new(($zip.Entries | Where-Object Name -Like '*.nuspec').Open())
        try { $nuspec = $reader.ReadToEnd() } finally { $reader.Dispose() }
    }
    finally { $zip.Dispose() }
    Assert-True ($nuspec.Contains('<packageType name="Template"')) 'The package does not declare PackageType=Template.'
    Assert-True (-not $nuspec.Contains('<dependency ')) 'The template package has dependencies.'
    Assert-True ($entries -contains 'content/templates/atya-admin/.template.config/template.json') 'The package has no template.json.'
    $forbidden = @($entries | Where-Object { $_ -match '\.(dll|exe|pdb|so|dylib|zip|nupkg|snupkg|user)$|(^|/)(bin|obj)/' })
    Assert-True ($forbidden.Count -eq 0) "The package has files it must not: $($forbidden -join ', ')"

    # Keep the machine's package cache and tool cache out of it: a local version can be packed again.
    $env:NUGET_PACKAGES = Join-Path $scratch 'nuget-packages'
    $env:DOTNET_CLI_HOME = Join-Path $scratch 'cli-home'

    Invoke-Dotnet new install $nupkg '--debug:custom-hive' $hive

    Write-Host "`n[default version] Checking the pinned version" -ForegroundColor Yellow
    Assert-GeneratedApp (New-App 'SmokeApp' $true '') 'SmokeApp' $true $defaultVersion

    $scenarios = @(
        @{ Name = 'SmokeApp'; Tests = $true },
        @{ Name = 'Acme.Help-Desk'; Tests = $false })
    $apps = @()
    foreach ($scenario in $scenarios) {
        Write-Host "`n[$($scenario.Name), tests=$($scenario.Tests)] Creating" -ForegroundColor Yellow
        $path = New-App $scenario.Name $scenario.Tests $AtyaAdminVersion
        Assert-GeneratedApp $path $scenario.Name $scenario.Tests $version
        $apps += @{ Path = $path; Name = $scenario.Name; Tests = $scenario.Tests }
    }

    $published = $false
    if (-not $PackageSource) {
        $published = Test-Published $version
        if ($env:GITHUB_OUTPUT) { Add-Content -LiteralPath $env:GITHUB_OUTPUT -Value "published=$("$published".ToLowerInvariant())" }
    }

    if ($ValidateOnly) {
        Write-Host "`n[OK] Package and generated files are valid." -ForegroundColor Green
        if (-not $PackageSource -and -not $published) {
            Write-Host "::notice title=Smoke test skipped::Atya.Admin $version is not on nuget.org yet, so a generated app cannot be restored."
        }
    }
    elseif (-not $PackageSource -and -not $published) {
        Write-Host "`n[SKIPPED] Atya.Admin $version is not on nuget.org yet, so a generated app cannot be restored or built." -ForegroundColor Yellow
        Write-Host 'The package and the generated files are valid. Pass -PackageSource and -AtyaAdminVersion to build against a local feed.'
    }
    else {
        foreach ($app in $apps) {
            Write-Host "`n[$($app.Name), tests=$($app.Tests)] Building with Atya.Admin $version" -ForegroundColor Yellow
            Test-App $app.Path $app.Name $app.Tests
        }
        Write-Host "`n[OK] All template smoke-test scenarios passed." -ForegroundColor Green
    }
}
finally {
    foreach ($variable in $environment.Keys) { [Environment]::SetEnvironmentVariable($variable, $environment[$variable]) }
    if ($KeepOutput) {
        Write-Host "Kept: $scratch"
    }
    elseif (Test-Path -LiteralPath $scratch) {
        # A build server can still hold a file for a moment, so a leftover is not a failure.
        Remove-Item -LiteralPath $scratch -Recurse -Force -ErrorAction Continue
    }
}
