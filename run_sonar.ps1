param(
    [Parameter(Mandatory = $true)]
    [string]$SONAR_TOKEN
)

Write-Host "Token: $SONAR_TOKEN"

dotnet sonarscanner begin  /k:"DotNetRestApi"   /d:sonar.host.url="http://localhost:9000"   /d:sonar.token="$SONAR_TOKEN"

dotnet restore
dotnet build --no-incremental
dotnet test --no-build

dotnet sonarscanner end   /d:sonar.token="$SONAR_TOKEN"

Write-Host "SonarQube analysis completed successfully."