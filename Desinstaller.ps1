<#
  Desinstaller.ps1 : retire Mr Duss (fichiers, clic droit, miniatures, raccourcis), ainsi que les restes de son
  ancien nom (Visionneuse 3D). Les réglages (%APPDATA%\MrDuss) et les images gardées (Images\Mr Duss) sont conservés.
  L'ancien gestionnaire de miniatures .3mf de Windows redevient actif automatiquement.
#>
$ErrorActionPreference = 'Continue'
$clsid = '{5C3B9E2A-7D41-4F7B-9A3E-3D6F1B2C8A91}'
$thumbIid = '{e357fccd-a995-4576-b01f-234630154e96}'
$classes = 'HKCU:\Software\Classes'

function Remove-KeyIfMatches([string]$path, [string]$expected) {
    $k = Get-Item -LiteralPath $path -ErrorAction SilentlyContinue
    if ($k -and $k.GetValue('') -eq $expected) { Remove-Item -LiteralPath $path -Recurse -Force }
}

foreach ($e in '.stl', '.3mf') {
    Remove-KeyIfMatches "$classes\$e\ShellEx\$thumbIid" $clsid
    Remove-KeyIfMatches "$classes\SystemFileAssociations\$e\ShellEx\$thumbIid" $clsid
    foreach ($verbKey in 'MrDuss', 'Visionneuse3D') { Remove-Item -LiteralPath "$classes\SystemFileAssociations\$e\shell\$verbKey" -Recurse -Force -ErrorAction SilentlyContinue }
    foreach ($p in 'MrDuss.Modele3D', 'Visionneuse3D.Modele3D') { Remove-ItemProperty -LiteralPath "$classes\$e\OpenWithProgids" -Name $p -ErrorAction SilentlyContinue }
}
# clic droit sur les images
foreach ($e in '.jpg', '.jpeg', '.png', '.webp', '.bmp') { Remove-Item -LiteralPath "$classes\SystemFileAssociations\$e\shell\MrDuss" -Recurse -Force -ErrorAction SilentlyContinue }
Remove-Item -LiteralPath "$classes\CLSID\$clsid" -Recurse -Force -ErrorAction SilentlyContinue
foreach ($p in 'MrDuss.Modele3D', 'Visionneuse3D.Modele3D') { Remove-Item -LiteralPath "$classes\$p" -Recurse -Force -ErrorAction SilentlyContinue }
foreach ($a in 'MrDuss.exe', 'Visionneuse3D.exe') { Remove-Item -LiteralPath "$classes\Applications\$a" -Recurse -Force -ErrorAction SilentlyContinue }
Remove-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Approved' -Name $clsid -ErrorAction SilentlyContinue
foreach ($l in 'Mr Duss.lnk', 'Mr Duss - clé API Claude.lnk', 'Visionneuse 3D.lnk', 'Visionneuse 3D - clé API Claude.lnk') {
    Remove-Item -LiteralPath (Join-Path ([Environment]::GetFolderPath('Programs')) $l) -Force -ErrorAction SilentlyContinue
}

Get-Process -Name 'MrDuss', 'Visionneuse3D' -ErrorAction SilentlyContinue | Stop-Process -Force
foreach ($d in 'Programs\MrDuss', 'Programs\Visionneuse3D') {
    $dest = Join-Path $env:LOCALAPPDATA $d
    Remove-Item -LiteralPath $dest -Recurse -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $dest) { Write-Host "Certains fichiers sont encore utilisés (miniatures) : supprime $dest après un redémarrage." -ForegroundColor Yellow }
}

Add-Type -Namespace MrDuss -Name Shell -MemberDefinition '[DllImport("shell32.dll")] public static extern void SHChangeNotify(int e, uint f, System.IntPtr a, System.IntPtr b);'
[MrDuss.Shell]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)
Write-Host 'Mr Duss désinstallé.' -ForegroundColor Green
