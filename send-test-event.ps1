#!/usr/bin/env pwsh
# Quick MQTT Test Message Publisher
# Usage: ./send-test-event.ps1 -Id 1 -Severity "Info" -Title "Test" -Topic "events/app"

param(
    [int]$Id = 1,
    [string]$Severity = "Info",
    [string]$Title = "Test Event",
    [string]$Description = "This is a test event",
    [string]$Source = "TestPublisher",
    [string]$Topic = "events/app",
    [string]$BrokerHost = "localhost",
    [int]$BrokerPort = 1883
)

# Create the JSON message
$message = @{
    Id = $Id
    Severity = $Severity
    Title = $Title
    Date = (Get-Date -Format "yyyy-MM-dd HH:mm:ss")
    Source = $Source
    Description = $Description
} | ConvertTo-Json

Write-Host "Sending event to MQTT broker at $BrokerHost`:$BrokerPort"
Write-Host "Topic: $Topic"
Write-Host "Message: $message"
Write-Host ""

# Try to publish using mosquitto_pub (if installed)
try {
    mosquitto_pub -h $BrokerHost -p $BrokerPort -t $Topic -m $message -q 1
    Write-Host "✓ Message published successfully!" -ForegroundColor Green
} catch {
    Write-Host "⚠ mosquitto_pub not found. Install with: choco install mqtt" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "Alternative: Use this C# code instead (add to your project):" -ForegroundColor Cyan
    Write-Host @"
using EventApp.Services;

var publisher = new MqttEventPublisher("localhost", 1883);
await publisher.PublishEventAsync(
    topic: "$Topic",
    id: $Id,
    severity: "$Severity",
    title: "$Title",
    date: DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
    source: "$Source",
    description: "$Description"
);
"@
}
