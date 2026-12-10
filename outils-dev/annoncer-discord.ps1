# Annonce une release GitHub dans un salon Discord, toujours avec la même mise en forme.
#   powershell -ExecutionPolicy Bypass -File outils-dev\annoncer-discord.ps1 -Quoi launcher [-Tag v1.1.3] [-Essai]
#   powershell -ExecutionPolicy Bypass -File outils-dev\annoncer-discord.ps1 -Quoi runner  [-Tag v1.2.3-t2.4] [-Essai]
# -Quoi launcher : dépôt du launcher, salon « mises à jour launcher » ;
# -Quoi runner   : dépôt du runner,   salon « mises à jour runner ».
# Sans -Tag : la dernière release. -Essai : affiche le message sans rien envoyer.
# Les liens des webhooks ne sont JAMAIS dans le dépôt : ils sont lus dans un fichier local
# (par défaut %APPDATA%\Leonida\discord-webhooks.json) :
#   { "launcher": "https://discord.com/api/webhooks/…", "runner": "https://discord.com/api/webhooks/…" }
# Il faut la commande « gh » (GitHub CLI) connectée.
param(
    [Parameter(Mandatory = $true)][ValidateSet('launcher', 'runner')][string]$Quoi,
    [string]$Tag = '',
    [string]$DepotLauncher = 'depre99ed/leonida-launcher',
    [string]$DepotRunner = 'depre99ed/t2s-daddy',
    [string]$Config = (Join-Path $env:APPDATA 'Leonida\discord-webhooks.json'),
    [switch]$Essai,
    [switch]$Modifier   # corrige l'annonce déjà postée pour ce tag au lieu d'en poster une nouvelle
)
$ErrorActionPreference = 'Stop'
$depot = if ($Quoi -eq 'launcher') { $DepotLauncher } else { $DepotRunner }

# 1. La release, telle que publiée sur GitHub.
$champs = 'tagName,name,body,url,publishedAt,assets'
$json = if ($Tag) { gh release view $Tag --repo $depot --json $champs } else { gh release view --repo $depot --json $champs }
if ($LASTEXITCODE -ne 0) { throw "Release introuvable sur $depot." }
$r = ($json -join "`n") | ConvertFrom-Json

# 2. Texte : le corps de la release, sans son titre (déjà dans l'annonce), ni les lignes
#    d'empreinte (dans un champ à part), coupé proprement sous la limite de Discord.
$lignes = ($r.body -replace "`r", '') -split "`n"
$lignes = $lignes | Where-Object { $_ -notmatch '^\s*#{1,3}\s' -and $_ -notmatch 'SHA-256' -and $_ -notmatch '^(Télécharge le|Download the|Windows 10/11)' }
$texte = (($lignes -join "`n") -replace "`n{3,}", "`n`n").Trim()
if ($texte.Length -gt 3500) { $texte = $texte.Substring(0, $texte.LastIndexOf("`n", 3500)).Trim() + "`n…" }

# Texte court écrit pour Discord, s'il existe : outils-dev\discord\<launcher|runner>-<tag>.md
# (une dizaine de lignes : ce qui change dans le launcher ou le runner, rien d'autre).
$court = Join-Path $PSScriptRoot "discord\$Quoi-$($r.tagName).md"
if (Test-Path $court) { $texte = ([IO.File]::ReadAllText($court, [Text.Encoding]::UTF8) -replace "`r", '').Trim() }

# 3. Ni liens ni empreintes dans le texte (choix de l'utilisateur) : un lien [texte](adresse) garde
#    son texte, une adresse seule est retirée.
$texte = [regex]::Replace($texte, '\[([^\]]+)\]\([^)]+\)', '$1')
$texte = [regex]::Replace($texte, '<?https?://\S+>?', '').Trim()

$miseAJour = if ($Quoi -eq 'launcher') {
    "Le launcher la propose tout seul au démarrage.`nThe launcher offers it on start."
} else {
    "Le launcher la propose tout seul au démarrage ; tes sauvegardes, réglages et cache des shaders sont gardés.`nThe launcher offers it on start; your saves, settings and shader cache are kept."
}

$champsEmbed = @(
    @{ name = 'Mettre à jour · Update'; value = $miseAJour; inline = $false }
)
# Le launcher seul a un lien (le runner s'installe depuis le launcher).
if ($Quoi -eq 'launcher') {
    $champsEmbed += @{ name = 'Télécharger · Download'; value = "[T2 Launcher](https://github.com/$depot/releases/latest)"; inline = $false }
}

$message = [ordered]@{
    username = if ($Quoi -eq 'launcher') { 'Mises à jour du launcher' } else { 'Mises à jour du runner' }
    allowed_mentions = @{ parse = @() }   # jamais de @everyone ni de mention par accident
    embeds = @(
        [ordered]@{
            title = $r.name
            description = $texte
            color = 0xFF3D8B
            fields = $champsEmbed
            footer = @{ text = 'v' + (($r.name -split ' ')[-1]) }
            timestamp = $r.publishedAt
        }
    )
}
$corps = $message | ConvertTo-Json -Depth 8

if ($Essai) { $corps; return }

# 4. Envoi au webhook du salon, lu dans le fichier local (jamais en paramètre ni dans le dépôt).
if (-not (Test-Path $Config)) { throw "Fichier des webhooks absent : $Config" }
$hooks = Get-Content $Config -Raw -Encoding UTF8 | ConvertFrom-Json
$url = $hooks.$Quoi
if ($url -notmatch '^https://(discord|discordapp)\.com/api/webhooks/\d+/[\w-]+$') { throw "Lien de webhook « $Quoi » absent ou invalide dans $Config." }
$octets = [Text.Encoding]::UTF8.GetBytes($corps)
# Numéro de chaque message envoyé, pour pouvoir le corriger plus tard (-Modifier) au lieu d'en poster un deuxième.
$journal = Join-Path (Split-Path $Config) 'discord-messages.json'
$ids = @{}
if (Test-Path $journal) { (Get-Content $journal -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $ids[$_.Name] = $_.Value } }
$cle = "$Quoi`:$($r.tagName)"
if ($Modifier) {
    if (-not $ids[$cle]) { throw "Aucun message connu pour $cle : rien à modifier." }
    Invoke-RestMethod -Method Patch -Uri "$url/messages/$($ids[$cle])" -ContentType 'application/json; charset=utf-8' -Body $octets | Out-Null
    Write-Host "Annonce modifiée dans le salon « $Quoi » : $($r.name)."
    return
}
$rep = Invoke-RestMethod -Method Post -Uri "$url`?wait=true" -ContentType 'application/json; charset=utf-8' -Body $octets
$ids[$cle] = $rep.id
[IO.File]::WriteAllText($journal, ($ids | ConvertTo-Json), (New-Object Text.UTF8Encoding($false)))
Write-Host "Annonce envoyée dans le salon « $Quoi » : $($r.name)."
