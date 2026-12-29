param([switch]$TestPackage, [switch]$TestUI)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
& .\Build.ps1
$src=@('KeyTrim','Setup','Tests','Build.ps1','Package.ps1','LICENSE.txt','ZASADY.txt','README.md','KeyTrim-Dla-AI.txt')
Compress-Archive -Path $src -DestinationPath '.\build\KeyTrim-Source.zip' -Force
$ddf=@(
    '.OPTION EXPLICIT',
    '.Set CabinetNameTemplate=studio.cab',
    '.Set DiskDirectoryTemplate=build',
    '.Set Cabinet=on',
    '.Set Compress=on',
    '.Set CompressionType=MSZIP',
    '.Set MaxDiskSize=0',
    '.Set InfFileName=build\studio.inf',
    '.Set RptFileName=build\studio.rpt',
    '"build\KeyTrim.exe" StudioExe',
    '"LICENSE.txt" LicenseDoc',
    '"ZASADY.txt" UseInfo',
    '"build\KeyTrim-Source.zip" SourceArchive'
)
Set-Content -Path build\install.ddf -Encoding Ascii -Value $ddf
& makecab.exe /V1 /F build\install.ddf | Out-Null
if($LASTEXITCODE -ne 0){throw 'Blad tworzenia archiwum CAB'}
$roslyn=Get-ChildItem 'C:\Program Files\dotnet\sdk\*\Roslyn\bincore\csc.dll' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$fx='C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2'
if(!(Test-Path $fx)){$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"}
$opts=@('/nologo','/nostdlib+','/noconfig','/optimize+','/deterministic+','/langversion:latest','/platform:anycpu','/utf8output','/codepage:65001')
foreach($r in 'mscorlib','System','System.Core','System.Xml','System.Xaml','WindowsBase','PresentationCore','PresentationFramework'){
   $file="$fx\$r.dll"
   if(!(Test-Path $file)){$file="$fx\WPF\$r.dll"}
   $opts+="/reference:$file"
}
& dotnet $roslyn.FullName @opts /target:exe /out:build\Pack.exe Setup\Pack.cs
if($LASTEXITCODE -ne 0){throw 'Blad kompilacji generatora MSI'}
& .\build\Pack.exe
if($LASTEXITCODE -ne 0){throw 'Blad pakowania MSI'}
if($TestPackage){
    & .\build\Pack.exe test
    if($LASTEXITCODE -ne 0){throw 'Blad przygotowania testu MSI'}
}
$ui=@('/target:winexe','/out:build\KeyTrim-Setup.exe','/win32manifest:KeyTrim\KeyTrim.manifest','/win32icon:build\KeyTrim.ico','/resource:build\KeyTrim.ico,Icon.ico','/resource:Setup\Install.xaml,Install.xaml','/resource:build\KeyTrim.msi,KeyTrim.msi','/resource:ZASADY.txt,ZASADY.txt','/resource:LICENSE.txt,LICENSE.txt','Setup\Install.cs')
$ui+=@('KeyTrim\Locale.cs','/resource:KeyTrim\Words.tsv,Words.tsv')
foreach($notice in Get-ChildItem KeyTrim\Notice.*.txt){$ui+="/resource:$($notice.FullName),$($notice.Name)"}
if($TestUI){$ui+=@('/target:exe','/out:build\SetupChecks.exe','/main:Packaging.SetupChecks','Tests\SetupChecks.cstest')}
& dotnet $roslyn.FullName @opts @ui
if($LASTEXITCODE -ne 0){throw 'Blad kompilacji instalatora'}
