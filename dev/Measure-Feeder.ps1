param(
    [string]$BaseUrl = "http://localhost:5232",
    [string]$Database = "DatabaseFeederSample",
    [long]$Customers = 250000
)
$ErrorActionPreference = "Stop"
$model = Invoke-RestMethod "$BaseUrl/api/feeder/model"
$customer = $model.entities | Where-Object name -eq Customer
$order = $model.entities | Where-Object name -eq Order
if (!$customer -or !$order) { throw "This benchmark requires the sample Customer and Order model." }
$payload = @{
    database = $Database
    tables = @(
        @{ entity = $customer.id; rowCount = $Customers },
        @{ entity = $order.id; rowCount = 1 }
    )
    relationships = @(
        @{ entity = $order.id; foreignKey = "CustomerId"; parentEntity = $customer.id; controlsQuantity = $true; minChildren = 3; maxChildren = 3 }
    )
} | ConvertTo-Json -Depth 6
$run = Invoke-RestMethod "$BaseUrl/api/feeder/runs" -Method Post -ContentType application/json -Body $payload
Write-Host "Run $($run.id): appending $($Customers * 4) rows to $Database"
do {
    Start-Sleep -Seconds 1
    $run = Invoke-RestMethod "$BaseUrl/api/feeder/runs/$($run.id)"
    Write-Progress -Activity "Generating sample data" -Status "$($run.rowsInserted) / $($run.totalRows)" -PercentComplete ($run.rowsInserted * 100.0 / $run.totalRows)
} while ($run.status -in @("queued", "running"))
Write-Progress -Activity "Generating sample data" -Completed
$seconds = ([DateTimeOffset]$run.finishedAt - [DateTimeOffset]$run.startedAt).TotalSeconds
[pscustomobject]@{
    RunId = $run.id
    Status = $run.status
    Rows = $run.rowsInserted
    Seconds = [Math]::Round($seconds, 2)
    RowsPerSecond = [Math]::Round($run.rowsInserted / [Math]::Max($seconds, 0.001))
    Error = $run.error
}
if ($run.status -ne "completed") { throw "Benchmark did not complete: $($run.error)" }
