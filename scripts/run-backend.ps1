$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'backend\ExamSphere.Api\ExamSphere.Api.csproj'
dotnet run --project $project
