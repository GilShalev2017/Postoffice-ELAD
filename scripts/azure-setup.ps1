# One-time setup: resource group, a GitHub-to-Azure OIDC identity, and the GitHub secrets/variables
# that deploy.yml needs. Requires: az (logged in to your Azure subscription) and gh (logged in to GitHub).
# Run after the Entra External ID tenant and app registrations exist (docs/DEPLOY.md, part 1).
param(
    [Parameter(Mandatory)] [string] $GitHubRepo,          # e.g. gil/Postoffice-ELAD
    [Parameter(Mandatory)] [string] $EntraTenantSubdomain, # e.g. gilbank  (from gilbank.ciamlogin.com)
    [Parameter(Mandatory)] [string] $EntraTenantId,        # external tenant id (GUID)
    [Parameter(Mandatory)] [string] $EntraSpaClientId,     # "bank-web" app registration client id
    [Parameter(Mandatory)] [string] $EntraApiClientId,     # "bank-api" app registration client id
    [string] $ResourceGroup = 'rg-banking-dev',
    [string] $Location = 'westeurope',
    [string] $NamePrefix = 'bank'
)
$ErrorActionPreference = 'Stop'

function Invoke-Checked {
    $exe, $rest = $args
    $output = & $exe @rest
    if ($LASTEXITCODE -ne 0) { throw "$exe $rest failed with exit code $LASTEXITCODE" }
    return $output
}

$subscriptionId = Invoke-Checked az account show --query id -o tsv
$tenantId = Invoke-Checked az account show --query tenantId -o tsv
Write-Host "Subscription $subscriptionId, tenant $tenantId"

Write-Host '0/4 Enabling the Azure services this app uses (one time per subscription)'
foreach ($ns in 'Microsoft.Web', 'Microsoft.Sql', 'Microsoft.OperationalInsights', 'Microsoft.Insights', 'Microsoft.KeyVault') {
    Invoke-Checked az provider register --namespace $ns --wait --output none
}

Write-Host '1/4 Resource group'
Invoke-Checked az group create --name $ResourceGroup --location $Location --output none
$rgId = Invoke-Checked az group show --name $ResourceGroup --query id -o tsv

Write-Host '2/4 Deployment identity for GitHub Actions (OIDC, no password)'
$appName = "github-deploy-$($GitHubRepo.Replace('/', '-'))"
$appId = Invoke-Checked az ad app list --display-name $appName --query '[0].appId' -o tsv
if (-not $appId) { $appId = Invoke-Checked az ad app create --display-name $appName --query appId -o tsv }
$spExists = Invoke-Checked az ad sp list --filter "appId eq '$appId'" --query '[0].id' -o tsv
if (-not $spExists) { Invoke-Checked az ad sp create --id $appId --output none }

# Owner on this resource group only: Bicep must create the Key Vault role assignment.
Invoke-Checked az role assignment create --assignee $appId --role Owner --scope $rgId --output none

# GitHub sends one of two subject formats for the same repo: the classic one, or (on newer
# accounts) one that includes the numeric owner and repo ids. Register both.
$ownerId = Invoke-Checked gh api "repos/$GitHubRepo" --jq '.owner.id'
$repoId = Invoke-Checked gh api "repos/$GitHubRepo" --jq '.id'
$owner, $repoName = $GitHubRepo.Split('/')
$subjects = @{
    'github-main'     = "repo:${GitHubRepo}:ref:refs/heads/main"
    'github-main-ids' = "repo:$owner@$ownerId/$repoName@${repoId}:ref:refs/heads/main"
}
foreach ($name in $subjects.Keys) {
    $existing = Invoke-Checked az ad app federated-credential list --id $appId --query "[?name=='$name'].name" -o tsv
    if ($existing) { continue }
    $credentialFile = New-TemporaryFile
    @{
        name      = $name
        issuer    = 'https://token.actions.githubusercontent.com'
        subject   = $subjects[$name]
        audiences = @('api://AzureADTokenExchange')
    } | ConvertTo-Json | Set-Content -Path $credentialFile
    Invoke-Checked az ad app federated-credential create --id $appId --parameters "@$credentialFile" --output none
    Remove-Item $credentialFile
}

Write-Host '3/4 GitHub secrets'
$chars = [char[]]'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789'
$sqlPassword = (-join (1..24 | ForEach-Object { $chars | Get-Random })) + 'aA1!'
Invoke-Checked gh secret set AZURE_CLIENT_ID --body $appId --repo $GitHubRepo
Invoke-Checked gh secret set AZURE_TENANT_ID --body $tenantId --repo $GitHubRepo
Invoke-Checked gh secret set AZURE_SUBSCRIPTION_ID --body $subscriptionId --repo $GitHubRepo
Invoke-Checked gh secret set SQL_ADMIN_PASSWORD --body $sqlPassword --repo $GitHubRepo

Write-Host '4/4 GitHub variables'
$variables = @{
    AZURE_RESOURCE_GROUP = $ResourceGroup
    NAME_PREFIX          = $NamePrefix
    ENTRA_API_AUTHORITY  = "https://$EntraTenantSubdomain.ciamlogin.com/$EntraTenantId/v2.0"
    ENTRA_SPA_AUTHORITY  = "https://$EntraTenantSubdomain.ciamlogin.com/$EntraTenantId/"
    ENTRA_SPA_CLIENT_ID  = $EntraSpaClientId
    ENTRA_API_CLIENT_ID  = $EntraApiClientId
}
foreach ($name in $variables.Keys) { Invoke-Checked gh variable set $name --body $variables[$name] --repo $GitHubRepo }

Write-Host 'Done. Push to main (or run the deploy workflow) to deploy.'
