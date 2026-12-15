$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'backend\ExamSphere.Api\ExamSphere.Api.csproj'
$projectDir = Split-Path -Parent $project

Write-Host "`nExamSphere local setup" -ForegroundColor Cyan
Write-Host "Project: $projectDir"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw '.NET SDK was not found. Install the .NET 10 SDK first.' }
if (-not (Get-Command psql -ErrorAction SilentlyContinue)) { throw 'psql was not found in PATH. Install PostgreSQL command-line tools or add its bin folder to PATH.' }

$securePassword = Read-Host 'PostgreSQL password for user postgres' -AsSecureString
$bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($securePassword)
try { $pgPassword = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }

$env:PGPASSWORD = $pgPassword
try {
    $exists = & psql -h localhost -U postgres -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname = 'examsphere_db';"
    if ($LASTEXITCODE -ne 0) { throw 'Could not connect to PostgreSQL. Check the password and PostgreSQL service.' }
    if (($exists -join '').Trim() -ne '1') {
        Write-Host 'Creating examsphere_db…' -ForegroundColor Yellow
        & createdb -h localhost -U postgres examsphere_db
        if ($LASTEXITCODE -ne 0) { throw 'Could not create examsphere_db.' }
    } else {
        Write-Host 'Database examsphere_db already exists.' -ForegroundColor Green
    }
}
finally {
    Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}

Write-Host 'Configuring local-only .NET User Secrets…' -ForegroundColor Yellow
$secretsId = Select-String -Path $project -Pattern '<UserSecretsId>(.+)</UserSecretsId>' -AllMatches
if (-not $secretsId) { dotnet user-secrets init --project $project | Out-Host }
$escapedPassword = $pgPassword.Replace('"', '""')
$connection = "Host=localhost;Port=5432;Database=examsphere_db;Username=postgres;Password=`"$escapedPassword`""
dotnet user-secrets set 'ConnectionStrings:DefaultConnection' $connection --project $project | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Could not save the database connection string to User Secrets.' }
$pgPassword = $null
$escapedPassword = $null
$connection = $null

$jwtBytes = New-Object byte[] 64
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($jwtBytes)
$rng.Dispose()
$jwtKey = [Convert]::ToBase64String($jwtBytes)
dotnet user-secrets set 'Jwt:Key' $jwtKey --project $project | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Could not save the JWT signing key to User Secrets.' }
dotnet user-secrets set 'Jwt:Issuer' 'ExamSphere' --project $project | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Could not save the JWT issuer to User Secrets.' }
dotnet user-secrets set 'Jwt:Audience' 'ExamSphere.Client' --project $project | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Could not save the JWT audience to User Secrets.' }
$secureDemoPassword = Read-Host 'Choose a unique demo password (at least 12 characters)' -AsSecureString
$demoBstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureDemoPassword)
try { $demoPassword = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($demoBstr) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($demoBstr) }
if ([string]::IsNullOrWhiteSpace($demoPassword) -or $demoPassword.Length -lt 12) {
    $demoPassword = $null
    throw 'The demo password must contain at least 12 characters.'
}
dotnet user-secrets set 'Seed:DemoPassword' $demoPassword --project $project | Out-Host
if ($LASTEXITCODE -ne 0) { $demoPassword = $null; throw 'Could not save the demo password to User Secrets.' }
$demoPassword = $null
$secureDemoPassword = $null

Write-Host 'Restoring backend packages…' -ForegroundColor Yellow
dotnet restore $project
if ($LASTEXITCODE -ne 0) { throw 'dotnet restore failed.' }

$env:PATH = "$env:PATH;$HOME\.dotnet\tools"
$tool = dotnet tool list --global | Select-String 'dotnet-ef'
if ($tool) { dotnet tool update --global dotnet-ef --version 10.0.16 | Out-Host }
else { dotnet tool install --global dotnet-ef --version 10.0.16 | Out-Host }
if ($LASTEXITCODE -ne 0) { throw 'Could not install/update dotnet-ef.' }

$migrationsDir = Join-Path $projectDir 'Migrations'
New-Item -ItemType Directory -Force -Path $migrationsDir | Out-Null
$existingMigration = Get-ChildItem -Path $migrationsDir -Filter '*_InitialCreate.cs' -ErrorAction SilentlyContinue
if (-not $existingMigration) {
    Write-Host 'Generating InitialCreate migration…' -ForegroundColor Yellow
    dotnet ef migrations add InitialCreate --project $project --startup-project $project
    if ($LASTEXITCODE -ne 0) { throw 'Migration generation failed. Review the build errors above.' }
}

Write-Host 'Applying database migration…' -ForegroundColor Yellow
dotnet ef database update --project $project --startup-project $project
if ($LASTEXITCODE -ne 0) { throw 'Database migration failed.' }

Write-Host "`nSetup completed." -ForegroundColor Green
Write-Host 'Demo accounts (Development only; all use the unique password you just configured in User Secrets):'
Write-Host '  admin@examsphere.local'
Write-Host '  examiner@examsphere.local'
Write-Host '  student@examsphere.local'
Write-Host "`nStart backend: dotnet run --project `"$project`""
Write-Host 'Start frontend in another terminal: cd frontend; npm install; npm run dev'
Write-Host 'Do not publish local user secrets or real credentials.'
