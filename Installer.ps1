<#
  Installer.ps1 : installe Mr Duss pour l'utilisateur courant (aucun droit administrateur requis).
   - copie dans %LOCALAPPDATA%\Programs\MrDuss
   - clic droit « Voir en 3D (Mr Duss) » sur les .stl et .3mf (directement dans Directory Opus ;
     dans l'Explorateur de Windows 11 : « Ouvrir avec » ou « Afficher plus d'options »)
   - miniatures des .stl et .3mf (Explorateur et Directory Opus)
   - raccourcis dans le menu Démarrer
   - remplace les entrées de l'ancien nom (« Visionneuse 3D ») : raccourcis, clic droit, « Ouvrir avec ».
     Les réglages (%APPDATA%\Visionneuse3D) sont recopiés par Mr Duss à son premier lancement ; l'ancien
     dossier de programme n'est pas supprimé (une ancienne fenêtre peut encore être ouverte).
  Option -ViderCacheMiniatures : vide le cache de miniatures de Windows (redémarre l'Explorateur, l'écran clignote).
  Option -GarderOuvert : ne ferme pas une fenêtre Mr Duss ouverte (la nouvelle version sert à la prochaine ouverture).
#>
[CmdletBinding()]
param([switch]$ViderCacheMiniatures, [switch]$GarderOuvert)
$ErrorActionPreference = 'Stop'

$src   = Join-Path $PSScriptRoot 'bin'
$dest  = Join-Path $env:LOCALAPPDATA 'Programs\MrDuss'
$clsid = '{5C3B9E2A-7D41-4F7B-9A3E-3D6F1B2C8A91}'
$thumbIid = '{e357fccd-a995-4576-b01f-234630154e96}'
$progId = 'MrDuss.Modele3D'
$verb   = 'Mr Duss dégradé complet FDM intégré au slicer'
$exts  = '.stl', '.3mf'
# images : plaque en peinture 3D couleur ou lithophanie
$imgVerb = 'Mr Duss dégradé complet FDM intégré au slicer : peinture 3D couleur / lithophanie'
$imgExts = '.jpg', '.jpeg', '.png', '.webp', '.bmp'
$files = 'MrDuss.exe', 'MrDuss.Miniatures.dll', 'MrDuss.ico'

foreach ($f in $files) {
    if (-not (Test-Path -LiteralPath (Join-Path $src $f))) { throw "Fichier manquant : $f (lance d'abord Compiler.ps1)" }
}

# ---------------------------------------------------------------- copie des fichiers
Write-Host "Installation dans $dest"
New-Item -ItemType Directory -Force -Path $dest | Out-Null
if (-not $GarderOuvert) { Get-Process -Name 'MrDuss' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue }
Get-ChildItem -LiteralPath $dest -Filter '*.old-*' -ErrorAction SilentlyContinue | ForEach-Object { try { Remove-Item -LiteralPath $_.FullName -Force -ErrorAction Stop } catch {} }
foreach ($f in $files) {
    $target = Join-Path $dest $f
    try { Copy-Item -LiteralPath (Join-Path $src $f) -Destination $target -Force -ErrorAction Stop }
    catch {
        # DLL déjà chargée par l'Explorateur / Opus : on la renomme (autorisé) puis on copie la nouvelle
        $old = "$target.old-" + (Get-Date -Format 'yyyyMMddHHmmss')
        Rename-Item -LiteralPath $target -NewName (Split-Path $old -Leaf)
        Copy-Item -LiteralPath (Join-Path $src $f) -Destination $target -Force
    }
}
$exe = Join-Path $dest 'MrDuss.exe'
$dll = Join-Path $dest 'MrDuss.Miniatures.dll'
$ico = Join-Path $dest 'MrDuss.ico'

function Set-Key([string]$path, [hashtable]$values) {
    if (-not (Test-Path -LiteralPath $path)) { New-Item -Path $path -Force | Out-Null }
    foreach ($k in $values.Keys) {
        if ($k -eq '') { Set-Item -LiteralPath $path -Value $values[$k] }
        else { New-ItemProperty -LiteralPath $path -Name $k -Value $values[$k] -PropertyType String -Force | Out-Null }
    }
}

$classes = 'HKCU:\Software\Classes'

# ---------------------------------------------------------------- ancien nom (Visionneuse 3D) : ses entrées sont remplacées
$oldProg = 'Visionneuse3D.Modele3D'
foreach ($e in $exts) {
    Remove-Item -LiteralPath "$classes\SystemFileAssociations\$e\shell\Visionneuse3D" -Recurse -Force -ErrorAction SilentlyContinue
    Remove-ItemProperty -LiteralPath "$classes\$e\OpenWithProgids" -Name $oldProg -ErrorAction SilentlyContinue
}
Remove-Item -LiteralPath "$classes\$oldProg" -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath "$classes\Applications\Visionneuse3D.exe" -Recurse -Force -ErrorAction SilentlyContinue
foreach ($l in 'Visionneuse 3D.lnk', 'Visionneuse 3D - clé API Claude.lnk') {
    Remove-Item -LiteralPath (Join-Path ([Environment]::GetFolderPath('Programs')) $l) -Force -ErrorAction SilentlyContinue
}

# ---------------------------------------------------------------- serveur COM des miniatures (.NET, par utilisateur)
$asmName = 'MrDuss.Miniatures, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null'
$codeBase = 'file:///' + ($dll -replace '\\', '/')
$com = @{ '' = 'mscoree.dll'; 'ThreadingModel' = 'Both'; 'Class' = 'Thumbnails3D.ThumbnailProvider'; 'Assembly' = $asmName; 'RuntimeVersion' = 'v4.0.30319'; 'CodeBase' = $codeBase }
Set-Key "$classes\CLSID\$clsid" @{ '' = 'Mr Duss - miniatures 3D (STL / 3MF)' }
Set-Key "$classes\CLSID\$clsid\InprocServer32" $com
$com.Remove('')
$com.Remove('ThreadingModel')
Remove-Item -LiteralPath "$classes\CLSID\$clsid\InprocServer32\1.0.0.0" -Recurse -Force -ErrorAction SilentlyContinue
Set-Key "$classes\CLSID\$clsid\InprocServer32\1.0.0.0" $com
Set-Key "$classes\CLSID\$clsid\Implemented Categories\{62C8FE65-4EBB-45e7-B440-6E39B2CDBF29}" @{}
Set-Key 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Approved' @{ $clsid = 'Mr Duss - miniatures 3D (STL / 3MF)' }

# ---------------------------------------------------------------- type de fichier "Modèle 3D" (pour « Ouvrir avec »)
Set-Key "$classes\$progId" @{ '' = 'Modèle 3D'; 'FriendlyTypeName' = 'Modèle 3D' }
Set-Key "$classes\$progId\DefaultIcon" @{ '' = "`"$ico`"" }
Set-Key "$classes\$progId\shell\open" @{ '' = $verb }
Set-Key "$classes\$progId\shell\open\command" @{ '' = "`"$exe`" `"%1`"" }
Set-Key "$classes\$progId\ShellEx\$thumbIid" @{ '' = $clsid }

Set-Key "$classes\Applications\MrDuss.exe" @{ 'FriendlyAppName' = 'Mr Duss' }
Set-Key "$classes\Applications\MrDuss.exe\DefaultIcon" @{ '' = "`"$ico`"" }
Set-Key "$classes\Applications\MrDuss.exe\shell\open\command" @{ '' = "`"$exe`" `"%1`"" }
foreach ($e in $exts) { Set-Key "$classes\Applications\MrDuss.exe\SupportedTypes" @{ $e = '' } }

foreach ($e in $exts) {
    # miniatures
    Set-Key "$classes\$e\ShellEx\$thumbIid" @{ '' = $clsid }
    Set-Key "$classes\SystemFileAssociations\$e\ShellEx\$thumbIid" @{ '' = $clsid }
    # « Ouvrir avec »
    Set-Key "$classes\$e\OpenWithProgids" @{ $progId = '' }
    # clic droit « Voir en 3D (Mr Duss) »
    Set-Key "$classes\SystemFileAssociations\$e\shell\MrDuss" @{ '' = $verb; 'MUIVerb' = $verb; 'Icon' = "`"$dest\MrDuss.ico`"" }
    Set-Key "$classes\SystemFileAssociations\$e\shell\MrDuss\command" @{ '' = "`"$exe`" `"%1`"" }
}
# clic droit sur les images : le logo de Mr Duss devant, pour le repérer parmi les autres entrées
foreach ($e in $imgExts) {
    Set-Key "$classes\SystemFileAssociations\$e\shell\MrDuss" @{ '' = $imgVerb; 'MUIVerb' = $imgVerb; 'Icon' = "`"$dest\MrDuss.ico`"" }
    Set-Key "$classes\SystemFileAssociations\$e\shell\MrDuss\command" @{ '' = "`"$exe`" `"%1`"" }
}

# ---------------------------------------------------------------- raccourcis menu Démarrer
$lnk = Join-Path ([Environment]::GetFolderPath('Programs')) 'Mr Duss.lnk'
$sh = New-Object -ComObject WScript.Shell
$s = $sh.CreateShortcut($lnk)
$s.TargetPath = $exe; $s.IconLocation = "$exe,0"; $s.Description = 'Mr Duss : modèles STL et 3MF, couleurs, bobines et Full Spectrum'; $s.WorkingDirectory = $dest
$s.Save()
$k = $sh.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'Mr Duss - clé API Claude.lnk'))
$k.TargetPath = $exe; $k.Arguments = '--cle'; $k.IconLocation = "$exe,0"; $k.Description = 'Saisir la clé API Claude pour la proposition de couleurs'; $k.WorkingDirectory = $dest
$k.Save()

# ---------------------------------------------------------------- prévenir Windows du changement d'associations
Add-Type -Namespace MrDuss -Name Shell -MemberDefinition '[DllImport("shell32.dll")] public static extern void SHChangeNotify(int e, uint f, System.IntPtr a, System.IntPtr b);'
[MrDuss.Shell]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)

if ($ViderCacheMiniatures) {
    Write-Host 'Vidage du cache de miniatures de Windows (redémarrage de l''Explorateur)...'
    Stop-Process -Name explorer -Force
    Start-Sleep -Seconds 2
    Get-ChildItem -Path (Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Explorer') -Filter 'thumbcache_*.db' -ErrorAction SilentlyContinue |
        ForEach-Object { try { Remove-Item -LiteralPath $_.FullName -Force -ErrorAction Stop } catch {} }
    Start-Process explorer.exe
}

Write-Host ''
Write-Host 'Mr Duss installé.' -ForegroundColor Green
Write-Host " - Clic droit sur un .stl / .3mf > « $verb » (Explorateur Windows 11 : « Ouvrir avec » ou « Afficher plus d'options »)."
Write-Host " - Clic droit sur une image (.jpg, .png, .webp, .bmp) > « $imgVerb »."
Write-Host ' - Miniatures : dans Directory Opus, utilise « Actualiser les vignettes » sur un dossier déjà affiché.'
Write-Host ' - Menu Démarrer : « Mr Duss ».'
$oldDir = Join-Path $env:LOCALAPPDATA 'Programs\Visionneuse3D'
if (Test-Path -LiteralPath $oldDir) { Write-Host " - Ancien dossier (Visionneuse 3D) laissé en place : $oldDir (à supprimer après fermeture de l'ancienne fenêtre)." }
