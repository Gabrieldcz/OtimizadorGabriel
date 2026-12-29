# Junta a tela (visual.xaml), as fotos e a fonte num arquivo só, que o build.cmd embute no exe.
# O nome OtimizadorGabriel.g.resources e os valores como Stream são o que o WPF exige para achar a fonte dentro do programa.
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$w = New-Object System.Resources.ResourceWriter (Join-Path $raiz 'visual.g.resources')
$arqs = @(Get-Item (Join-Path $raiz 'visual.xaml')) + @(Get-ChildItem (Join-Path $raiz 'fotos') -Filter *.jpg) + @(Get-ChildItem (Join-Path $raiz 'fontes') -Filter *.ttf)
foreach ($a in $arqs) {
    $chave = $a.FullName.Substring($raiz.Length + 1).Replace('\', '/').ToLowerInvariant()
    $w.AddResource($chave, (New-Object System.IO.MemoryStream (, [System.IO.File]::ReadAllBytes($a.FullName))), $true)
}
$w.Close()
