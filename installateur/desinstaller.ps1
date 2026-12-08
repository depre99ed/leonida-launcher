# Désinstallation du launcher (appelée par Paramètres > Applications).
# Les runners installés et leurs sauvegardes ne sont supprimés que si le joueur le demande.
param()
Add-Type -AssemblyName System.Windows.Forms
$ici = $PSScriptRoot
$marque = Get-Content (Join-Path $ici 'marque.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$nom = if ($marque.nom) { $marque.nom } else { 'Launcher' }
$id = if ($marque.id) { $marque.id } else { $nom }
$fr = (Get-Culture).TwoLetterISOLanguageName -eq 'fr'
function T($a, $b) { if ($fr) { $a } else { $b } }

$r = [System.Windows.Forms.MessageBox]::Show((T "Désinstaller $nom ?" "Uninstall $nom?"), $nom, 'YesNo', 'Question')
if ($r -ne 'Yes') { exit }
$tout = [System.Windows.Forms.MessageBox]::Show(
    (T "Supprimer aussi les runners installés par le launcher et LEURS SAUVEGARDES ?`n`nNon : ils restent dans le dossier « installations » (et tes configs dans « donnees »)." `
       "Also delete the runners installed by the launcher and THEIR SAVES?`n`nNo: they stay in the `"installations`" folder (and your configs in `"donnees`")."),
    $nom, 'YesNo', 'Warning', 'Button2')

Get-Process | Where-Object { $_.Path -and $_.Path.StartsWith($ici, [StringComparison]::OrdinalIgnoreCase) } | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1
foreach ($l in @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Programs'))) {
    Remove-Item (Join-Path $l "$nom.lnk") -ErrorAction SilentlyContinue
}
Remove-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$id" -Recurse -ErrorAction SilentlyContinue
$garder = if ($tout -eq 'Yes') { @() } else { @('installations', 'donnees', 'runners') }
Get-ChildItem $ici -Force | Where-Object { $garder -notcontains $_.Name } | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
if ($tout -eq 'Yes') { Set-Location $env:TEMP; Remove-Item $ici -Recurse -Force -ErrorAction SilentlyContinue }
