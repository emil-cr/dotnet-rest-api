$SONAR_TOKEN='squ_450b07929be856d8f206a0333789ff9c657996db'

dotnet sonarscanner begin  /k:"DotNetRestApi"   /d:sonar.host.url="http://localhost:9000"   /d:sonar.token="$SONAR_TOKEN"

dotnet restore
dotnet build --no-incremental
dotnet test --no-build

dotnet sonarscanner end   /d:sonar.token="$SONAR_TOKEN"

Write-Host "SonarQube analysis completed successfully."