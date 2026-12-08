# Capture de la maquette du launcher (serveur outils-dev\serveur.py sur le port 8765) avec Chrome
# sans fenêtre, en 1280 x 720 à l'échelle 1,5, puis zooms sur le bouton, le dock et la fenêtre.
param([string]$Sortie = (Join-Path $PSScriptRoot '..\captures\v3'))
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Sortie | Out-Null
$chrome = 'C:\Program Files\Google\Chrome\Application\chrome.exe'
# Profil neuf à chaque fois : sinon Chrome garde l'ancien CSS/JS en cache.
$profil = Join-Path $env:TEMP ("chrome-capture-launcher-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
function Rogner($src, $dst, $x, $y, $w, $h) {
  $b = New-Object System.Drawing.Bitmap $src
  $c = $b.Clone((New-Object System.Drawing.Rectangle $x, $y, $w, $h), $b.PixelFormat)
  $c.Save($dst, [System.Drawing.Imaging.ImageFormat]::Png); $c.Dispose(); $b.Dispose()
}
foreach ($c in @(@('enjeu', '?jeu=enjeu&session=1'), @('ferme', '?session=1'))) {
  $f = Join-Path $Sortie "accueil-$($c[0]).png"
  Start-Process -FilePath $chrome -ArgumentList '--headless=new', "--user-data-dir=$profil", "--screenshot=$f", '--window-size=1280,720', '--force-device-scale-factor=1.5', '--virtual-time-budget=6000', '--hide-scrollbars', "http://localhost:8765/$($c[1])" -Wait -WindowStyle Hidden
}
Rogner "$Sortie\accueil-enjeu.png" "$Sortie\zoom-arreter.png" 1390 690 520 230
Rogner "$Sortie\accueil-ferme.png" "$Sortie\zoom-jouer.png" 1390 690 520 230
Rogner "$Sortie\accueil-enjeu.png" "$Sortie\zoom-dock.png" 480 950 960 130
Rogner "$Sortie\accueil-enjeu.png" "$Sortie\zoom-fenetre.png" 1780 0 140 80
"captures dans $Sortie"
