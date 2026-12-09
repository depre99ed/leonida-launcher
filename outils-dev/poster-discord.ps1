# Poste (ou corrige avec -Modifier) un message Discord tout prêt, écrit en JSON (format webhook :
# username, embeds…), dans un salon dont le webhook est rangé hors dépôt.
#   powershell -ExecutionPolicy Bypass -File outils-dev\poster-discord.ps1 -Salon aide -Fichier outils-dev\discord\aide-installation.json [-Modifier] [-Essai]
# Webhooks : %APPDATA%\Leonida\discord-webhooks.json ({ "launcher": …, "runner": …, "aide": … }).
# Le numéro du message est gardé dans discord-messages.json (clé « salon:nom du fichier ») pour -Modifier.
param(
    [Parameter(Mandatory = $true)][string]$Salon,
    [Parameter(Mandatory = $true)][string]$Fichier,
    [string]$Config = (Join-Path $env:APPDATA 'Leonida\discord-webhooks.json'),
    [switch]$Modifier,
    [switch]$Essai
)
$ErrorActionPreference = 'Stop'
$corps = [IO.File]::ReadAllText((Resolve-Path $Fichier), [Text.Encoding]::UTF8)
$null = $corps | ConvertFrom-Json   # refuse un JSON invalide avant tout envoi
if ($Essai) { $corps; return }

$hooks = Get-Content $Config -Raw -Encoding UTF8 | ConvertFrom-Json
$url = $hooks.$Salon
if ($url -notmatch '^https://(discord|discordapp)\.com/api/webhooks/\d+/[\w-]+$') { throw "Webhook « $Salon » absent ou invalide dans $Config." }
$octets = [Text.Encoding]::UTF8.GetBytes($corps)
$journal = Join-Path (Split-Path $Config) 'discord-messages.json'
$ids = @{}
if (Test-Path $journal) { (Get-Content $journal -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $ids[$_.Name] = $_.Value } }
$cle = "$Salon`:" + [IO.Path]::GetFileNameWithoutExtension($Fichier)
if ($Modifier) {
    if (-not $ids[$cle]) { throw "Aucun message connu pour $cle : rien à modifier." }
    Invoke-RestMethod -Method Patch -Uri "$url/messages/$($ids[$cle])" -ContentType 'application/json; charset=utf-8' -Body $octets | Out-Null
    Write-Host "Message modifié ($cle)."
    return
}
$rep = Invoke-RestMethod -Method Post -Uri "$url`?wait=true" -ContentType 'application/json; charset=utf-8' -Body $octets
$ids[$cle] = $rep.id
[IO.File]::WriteAllText($journal, ($ids | ConvertTo-Json), (New-Object Text.UTF8Encoding($false)))
Write-Host "Message posté ($cle)."
