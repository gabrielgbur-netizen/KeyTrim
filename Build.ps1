param([switch]$Tests)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$null = New-Item -ItemType Directory -Force -Path 'build'
$src=Join-Path $PSScriptRoot 'KeyTrim'
$icon=Join-Path $PSScriptRoot 'build\KeyTrim.ico'
if (!(Test-Path -LiteralPath $icon) -or (Get-Item "$src\Logo.png").LastWriteTime -gt (Get-Item $icon).LastWriteTime) {
    Add-Type -AssemblyName System.Drawing
    $logo=[Drawing.Image]::FromFile("$src\Logo.png")
    $sizes=16,20,24,32,40,48,64,96,128,256
    $offset=6+$sizes.Length*16
    $data=[Collections.Generic.List[byte[]]]::new()
    $writer=[IO.BinaryWriter]::new([IO.File]::Create($icon))
    try {
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]$sizes.Length)
        foreach($size in $sizes){
            $bitmap=[Drawing.Bitmap]::new($size,$size)
            $graphics=[Drawing.Graphics]::FromImage($bitmap)
            $graphics.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $graphics.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $graphics.DrawImage($logo,0,0,$size,$size)
            $buf=[IO.MemoryStream]::new()
            $bitmap.Save($buf,[Drawing.Imaging.ImageFormat]::Png)
            $bytes=$buf.ToArray()
            $data.Add($bytes)
            $writer.Write([byte]($size%256))
            $writer.Write([byte]($size%256))
            $writer.Write([uint16]0)
            $writer.Write([uint16]1)
            $writer.Write([uint16]32)
            $writer.Write([uint32]$bytes.Length)
            $writer.Write([uint32]$offset)
            $offset+=$bytes.Length
            $buf.Dispose()
            $graphics.Dispose()
            $bitmap.Dispose()
        }
        foreach($bytes in $data){$writer.Write($bytes)}
    }finally{$writer.Dispose();$logo.Dispose()}
}
$roslyn=Get-ChildItem 'C:\Program Files\dotnet\sdk\*\Roslyn\bincore\csc.dll' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if(!$roslyn){throw 'Zainstaluj .NET SDK (wersja 8 lub nowsza).'}
$fx='C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2'
if(!(Test-Path $fx)){$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"}
$refs='mscorlib','System','System.Core','System.Xml','System.Runtime.Serialization','System.Security','System.Xaml','WindowsBase','PresentationCore','PresentationFramework'
$opts=@('/nologo','/nostdlib+','/noconfig','/target:winexe','/optimize+','/deterministic+','/langversion:latest','/platform:anycpu','/utf8output','/codepage:65001','/out:build\KeyTrim.exe','/win32manifest:KeyTrim\KeyTrim.manifest','/win32icon:build\KeyTrim.ico','/resource:KeyTrim\Logo.png,Logo.png','/resource:KeyTrim\Window.xaml,Window.xaml')
foreach($r in $refs){
   $file="$fx\$r.dll"
   if(!(Test-Path $file)){$file="$fx\WPF\$r.dll"}
   $opts+="/reference:$file"
}
$opts+=@('/resource:LICENSE.txt,LICENSE.txt','/resource:ZASADY.txt,ZASADY.txt')
$opts+='/resource:KeyTrim\Words.tsv,Words.tsv'
foreach($notice in Get-ChildItem KeyTrim\Notice.*.txt){$opts+="/resource:$($notice.FullName),$($notice.Name)"}
$opts+=(Get-ChildItem -LiteralPath $src -Filter '*.cs').FullName
if($Tests){
    $opts+="/reference:$fx\System.Windows.Forms.dll"
    $opts+="/reference:$fx\System.Drawing.dll"
    $opts+=@('/target:exe','/out:build\Checks.exe','/main:KeyTrim.Checks')
    $opts+=(Get-ChildItem -LiteralPath .\Tests -Filter '*.cs').FullName
}
& dotnet $roslyn.FullName @opts
if ($LASTEXITCODE -ne 0){throw 'Kompilacja nie powiodla sie.'}
