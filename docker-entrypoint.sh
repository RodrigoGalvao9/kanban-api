#!/bin/sh
set -eu

/app/efbundle --connection "${ConnectionStrings__Default:-Data Source=/app/data/kanban.db}"
exec dotnet /app/Kanban.Api.dll
