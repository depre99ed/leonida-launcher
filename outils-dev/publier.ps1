# Fabrique la version publique du launcher (rien n'est mis en ligne) :
#   dist\<Nom>-<version>-portable.zip  et  dist\<Nom>-<version>-setup.exe
# Le nom, l'icône et les dépôts GitHub sont ceux de la version publique (pas ceux de la copie
# personnelle). Le .NET est inclus : rien d'autre à installer chez le joueur.
# Usage : powershell -ExecutionPolicy Bypass -File outils-dev\publier.ps1 [-Depot proprio/launcher] [-RunnerNom "T2's Daddy" -RunnerDepot depre99ed/t2s-daddy]
# Archive du runner publiée sur ce dépôt : t2s-daddy-v1.2.3-t2.2-windows-FULL.zip (FULL gardé pour que le sélecteur la préfère).
param(
    [string]$Nom = 'T2 Launcher',
    [string]$Icone = (Join-Path (Split-Path $PSScriptRoot -Parent) 'marque\leonida.ico'),
    [string]$Depot = '',
    [string]$RunnerNom = "T2's Daddy",
    [string]$RunnerDepot = '',
    [string]$Editeur = ''
)
$ErrorActionPreference = 'Stop'
$source = Split-Path $PSScriptRoot -Parent
$dist = Join-Path $source 'dist'
$app = Join-Path $dist 'app'
$icone = (Resolve-Path $Icone).Path
[xml]$proj = Get-Content (Join-Path $source 'Leonida.csproj') -Raw
$version = $proj.Project.PropertyGroup.Version | Select-Object -First 1
$id = ($Nom -replace '[^A-Za-z0-9]', '')
$fichier = ($Nom -replace '[^A-Za-z0-9-]+', '-').Trim('-')

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
New-Item -ItemType Directory -Force $app | Out-Null

Write-Host "1/4 Compilation (.NET inclus, priorité basse)…"
$p = Start-Process -FilePath 'dotnet' -ArgumentList @('publish', "`"$source\Leonida.csproj`"", '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
    "-p:ApplicationIcon=`"$icone`"", "-p:Product=`"$Nom`"", '-nologo', '-v', 'q', '-o', "`"$app`"") -NoNewWindow -PassThru
$null = $p.Handle   # PowerShell 5.1 : sans ça, ExitCode reste vide
try { $p.PriorityClass = 'BelowNormal' } catch { }
$p.WaitForExit()
if ($p.ExitCode -ne 0) { throw "La compilation a échoué ($($p.ExitCode))." }

Write-Host "2/4 Marque, icône, désinstallation…"
Copy-Item $icone (Join-Path $app 'icone.ico') -Force
Copy-Item (Join-Path $source 'LICENSE') (Join-Path $app 'LICENSE.txt') -Force
$marque = [ordered]@{ nom = $Nom; id = $id; icone = 'icone.ico'; depot = $Depot }
if ($RunnerDepot) { $marque.runnerDefaut = [ordered]@{ nom = $RunnerNom; depot = $RunnerDepot } }
[IO.File]::WriteAllText((Join-Path $app 'marque.json'), ($marque | ConvertTo-Json -Depth 4), (New-Object Text.UTF8Encoding($false)))
# Contrôle : sans ces deux fichiers, la fenêtre, la barre des tâches et les jeux de raccourcis n'auraient pas l'icône de la marque.
$verif = Get-Content (Join-Path $app 'marque.json') -Raw -Encoding UTF8 | ConvertFrom-Json
if ($verif.nom -ne $Nom -or -not (Test-Path (Join-Path $app $verif.icone))) { throw "marque.json ou son icône manque dans le dossier publié." }
Add-Type -AssemblyName System.Drawing
if (-not [System.Drawing.Icon]::ExtractAssociatedIcon((Join-Path $app 'Leonida.exe'))) { throw "Leonida.exe n'a pas d'icône intégrée." }
# PowerShell 5.1 ne lit l'UTF-8 accentué qu'avec un BOM.
$ps1 = [IO.File]::ReadAllText((Join-Path $source 'installateur\desinstaller.ps1'), [Text.Encoding]::UTF8)
[IO.File]::WriteAllText((Join-Path $app 'desinstaller.ps1'), $ps1, (New-Object Text.UTF8Encoding($true)))
# Rien de personnel : pas de données, de runners ni d'icône tirée du jeu.
foreach ($x in 'donnees', 'runners', 'installations', 'icone-vi.ico', 'source') { Remove-Item (Join-Path $app $x) -Recurse -Force -ErrorAction SilentlyContinue }
Get-ChildItem $app -Filter '*.pdb' | Remove-Item -Force
# Les versions 1.0.x se mettent à jour en cherchant l'exe sous son ancien nom (écrit en morceaux) :
# l'archive en contient une copie qui relance simplement Leonida.exe, puis s'efface (src\Heritage.cs).
Copy-Item (Join-Path $app 'Leonida.exe') (Join-Path $app ('Launcher' + 'GT' + 'A6' + '.exe')) -Force

Write-Host "3/4 Archive portable…"
$zip = Join-Path $dist "$fichier-$version-portable.zip"
# Pas Compress-Archive ni ZipFile.CreateFromDirectory : sous PowerShell 5.1 ils écrivent les
# chemins avec « \ », ce qui cassait l'installateur (« runtimes\win-x64\ » pris pour un fichier).
# Chaque fichier est ajouté sous un nom en « / », comme le veut le format zip.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$base = (Resolve-Path $app).Path.TrimEnd('\') + '\'
$NomLauncher = $Nom
$archive =[IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
try {
    Get-ChildItem $app -Recurse -File | ForEach-Object {
        # Pas « $nom » : PowerShell ignore la casse, il écraserait $Nom (nom du launcher).
        $entree = $_.FullName.Substring($base.Length).Replace('\', '/')
        $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $entree, [IO.Compression.CompressionLevel]::Optimal)
    }
} finally { $archive.Dispose() }
if ($Nom -ne $NomLauncher) { throw "Le nom du launcher a été écrasé pendant l'archive ($Nom)." }

Write-Host "4/4 Installateur…"
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$txt = Join-Path $dist 'marque.txt'
[IO.File]::WriteAllText($txt, "nom=$Nom`nversion=$version`nediteur=$Editeur`nexe=Leonida.exe`nid=$id`n", (New-Object Text.UTF8Encoding($false)))
$setup = Join-Path $dist "$fichier-$version-setup.exe"
& $csc /nologo /target:winexe /optimize+ "/out:$setup" "/win32icon:$icone" "/resource:$zip,app.zip" "/resource:$txt,marque.txt" `
    /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    (Join-Path $source 'installateur\Setup.cs')
if ($LASTEXITCODE -ne 0) { throw "L'installateur n'a pas pu être compilé." }
Remove-Item $txt

Get-ChildItem $dist -File | ForEach-Object {
    '{0,-48} {1,8:N1} Mo  SHA-256 {2}' -f $_.Name, ($_.Length / 1MB), (Get-FileHash $_.FullName -Algorithm SHA256).Hash
}
