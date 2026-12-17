# Registers GitHub's ID-based OIDC subject for this repo, then re-runs the failed deploy.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

$appId = '5e662a6b-8430-4ade-8bba-a4989f7711d7'
$file = New-TemporaryFile
@{
    name      = 'github-main-ids'
    issuer    = 'https://token.actions.githubusercontent.com'
    subject   = 'repo:GilShalev2017@25343372/Postoffice-ELAD@1501242491:ref:refs/heads/main'
    audiences = @('api://AzureADTokenExchange')
} | ConvertTo-Json | Set-Content -Path $file

$existing = az ad app federated-credential list --id $appId --query "[?name=='github-main-ids'].name" -o tsv
if (-not $existing) {
    az ad app federated-credential create --id $appId --parameters "@$file" --output none
    if ($LASTEXITCODE -ne 0) { throw 'Could not create the federated credential.' }
    Write-Host 'Federated credential added. Waiting 60 seconds for Azure to pick it up...'
    Start-Sleep -Seconds 60
} else {
    Write-Host 'Federated credential already exists.'
}
Remove-Item $file

gh run rerun --failed --repo GilShalev2017/Postoffice-ELAD
Start-Sleep -Seconds 5
gh run watch --repo GilShalev2017/Postoffice-ELAD
