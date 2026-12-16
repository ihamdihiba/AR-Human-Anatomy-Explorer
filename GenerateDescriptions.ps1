
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

$parts = Get-Content "Assets/OrganParts.txt"
$results = @()
$organ = ""

foreach ($line in $parts) {
    $line = $line.Trim()

    if ($line -eq "") {
        continue
    }

    if ($line.StartsWith("ORGAN:")) {
        $organ = $line.Replace("ORGAN:", "").Trim()
        continue
    }

    Write-Host "Generating: $organ - $line"

    if ($line -eq "Object_5.005") {
        $description = "Anatomical identification pending."
    }
    else {
        $prompt = "Describe $line in the human $organ in two simple sentences under 35 words. Explain its function. Return only the description in English."

        $body = @{
            model = "qwen2.5:1.5b"
            prompt = $prompt
            stream = $false
        } | ConvertTo-Json

        $response = Invoke-RestMethod -Uri "http://localhost:11434/api/generate" -Method Post -ContentType "application/json" -Body $body

        $description = $response.response.Trim()
    }

    $results += @{
        organ = $organ
        name = $line
        description = $description
    }
}

New-Item -ItemType Directory -Force -Path "Assets/Resources" | Out-Null

$json = @{ parts = $results } | ConvertTo-Json -Depth 5

Set-Content -Path "Assets/Resources/descriptions.json" -Value $json -Encoding UTF8

Write-Host "Finished! $($results.Count) descriptions saved."
