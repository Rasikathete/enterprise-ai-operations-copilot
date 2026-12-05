# Starts all 3 EnterpriseAI services in separate PowerShell windows
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$root\ai-service-python'; .\.venv\Scripts\python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8001"
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$root\backend-dotnet\EnterpriseAI.Api'; dotnet run --urls http://127.0.0.1:5050"
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$root\frontend'; npm.cmd run dev"

Write-Host "Launched Python AI (:8001), .NET API (:5050), and React UI (:5173) in separate windows." -ForegroundColor Green
