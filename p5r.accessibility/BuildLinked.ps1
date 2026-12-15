# Set Working Directory
Split-Path $MyInvocation.MyCommand.Path | Push-Location
[Environment]::CurrentDirectory = $PWD

Remove-Item "$env:RELOADEDIIMODS/p5r.accessibility/*" -Force -Recurse
dotnet publish "./p5r.accessibility.csproj" -c Release -o "$env:RELOADEDIIMODS/p5r.accessibility" /p:OutputPath="./bin/Release" /p:ReloadedILLink="true"

# Restore Working Directory
Pop-Location
