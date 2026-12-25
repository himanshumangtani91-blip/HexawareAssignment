# Database-First EF Core Scaffolding Script (SQL Server LocalDB .mdf)
# Ensures App_Data\CountryDocumentSubmission.mdf exists with database/schema.sql applied,
# then reverse-engineers AppDbContext + entity models into backend/CountryDocumentSubmission.Api/Data/Scaffolded.
# (You can also run Reverse Engineer / View DbContext Model Diagram directly in Visual Studio
#  using the free "EF Core Power Tools" extension connected to App_Data\CountryDocumentSubmission.mdf.)

param(
    [string]$MdfPath = (Join-Path (Split-Path -Parent $PSScriptRoot) "backend\CountryDocumentSubmission.Api\App_Data\CountryDocumentSubmission.mdf"),
    [string]$DatabaseName = "CountryDocumentSubmission"
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$apiProject = Join-Path $repoRoot "backend\CountryDocumentSubmission.Api\CountryDocumentSubmission.Api.csproj"
$schemaSql = Join-Path $PSScriptRoot "schema.sql"
$seedSql = Join-Path $PSScriptRoot "seed.sql"

sqllocaldb start MSSQLLocalDB | Out-Null

$mdfDir = Split-Path -Parent $MdfPath
New-Item -ItemType Directory -Force -Path $mdfDir | Out-Null
$ldfPath = [System.IO.Path]::ChangeExtension($MdfPath, ".ldf")

$connStr = "Server=(localdb)\MSSQLLocalDB;AttachDbFilename=$MdfPath;Initial Catalog=$DatabaseName;Integrated Security=True;TrustServerCertificate=True;MultipleActiveResultSets=True"

Write-Host "1. Ensuring LocalDB .mdf exists and applying $schemaSql + $seedSql ..."
$sqlClientDll = Get-ChildItem "$env:USERPROFILE\.nuget\packages\microsoft.data.sqlclient\*\lib\net8.0\Microsoft.Data.SqlClient.dll" | Sort-Object FullName -Descending | Select-Object -First 1

# Use sqlcmd if available; otherwise use the API's DatabaseInitializer via dotnet build / PowerShell SqlConnection
$sqlcmd = Get-Command sqlcmd -ErrorAction SilentlyContinue
if (-not (Test-Path $MdfPath)) {
    $createSql = @"
IF DB_ID(N'$DatabaseName') IS NOT NULL
BEGIN
    ALTER DATABASE [$DatabaseName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [$DatabaseName];
END;
CREATE DATABASE [$DatabaseName]
    ON (NAME = N'$DatabaseName', FILENAME = N'$MdfPath')
    LOG ON (NAME = N'${DatabaseName}_log', FILENAME = N'$ldfPath');
"@
    if ($sqlcmd) {
        sqlcmd -S "(localdb)\MSSQLLocalDB" -d master -b -Q $createSql | Out-Null
    } else {
        Add-Type -AssemblyName System.Data
        $masterConn = New-Object System.Data.SqlClient.SqlConnection "Server=(localdb)\MSSQLLocalDB;Database=master;Integrated Security=True;"
        $masterConn.Open()
        try {
            $cmd = $masterConn.CreateCommand()
            $cmd.CommandText = $createSql
            [void]$cmd.ExecuteNonQuery()
        } finally {
            $masterConn.Close()
        }
    }
}

$schemaText = Get-Content -Raw -Encoding UTF8 $schemaSql
$seedText = Get-Content -Raw -Encoding UTF8 $seedSql

if ($sqlcmd) {
    sqlcmd -S "(localdb)\MSSQLLocalDB" -d $DatabaseName -I -b -i $schemaSql | Out-Null
    sqlcmd -S "(localdb)\MSSQLLocalDB" -d $DatabaseName -I -b -i $seedSql | Out-Null
} else {
    Add-Type -AssemblyName System.Data
    $dbConn = New-Object System.Data.SqlClient.SqlConnection $connStr
    $dbConn.Open()
    try {
        $cmd1 = $dbConn.CreateCommand()
        $cmd1.CommandText = $schemaText
        [void]$cmd1.ExecuteNonQuery()

        $cmd2 = $dbConn.CreateCommand()
        $cmd2.CommandText = $seedText
        [void]$cmd2.ExecuteNonQuery()
    } finally {
        $dbConn.Close()
    }
}

Write-Host "2. Scaffolding EF Core DbContext and entities from SQL Server LocalDB .mdf ..."
dotnet ef dbcontext scaffold $connStr Microsoft.EntityFrameworkCore.SqlServer `
    --configuration Release `
    --project $apiProject `
    --startup-project $apiProject `
    --context AppDbContext `
    --context-dir Data/Scaffolded `
    --output-dir Data/Scaffolded/Entities `
    --namespace CountryDocumentSubmission.Api.Data.Scaffolded.Entities `
    --context-namespace CountryDocumentSubmission.Api.Data.Scaffolded `
    --no-onconfiguring `
    --force

Write-Host "Done! LocalDB .mdf is at $MdfPath and EF Core entities are in backend/CountryDocumentSubmission.Api/Data/Scaffolded."
