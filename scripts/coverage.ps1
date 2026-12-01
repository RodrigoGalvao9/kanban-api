Remove-Item -Recurse -Force TestResults, coveragereport -ErrorAction SilentlyContinue

dotnet test --settings coverlet.runsettings --collect:"XPlat Code Coverage" --results-directory ./TestResults

reportgenerator -reports:"TestResults/**/coverage.cobertura.xml" -targetdir:"coveragereport" -reporttypes:"Html;TextSummary"