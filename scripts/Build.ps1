[CmdletBinding()]
param([string]$Rustc = 'rustc.exe')
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $out = 'dist/Diktator'
    $engine = "$out/engine"
    New-Item -ItemType Directory -Force $engine | Out-Null
    $revision = '70ba462fabf7683f1da0252f8223a94396aca4f6'
    $models = @{
        'en-ru-uk.tzf.gz' = '5215D4E6C90B9C119F1267862D83833BA5B6EA9C28C5DF4EBEFE4265E26F2F53'
        'silero_vad.onnx.gz' = '4F4FD094F7D05A852D037C5C190C91FD2C0B87047F4F788DA63AD7322E7FBC13'
    }
    foreach ($name in $models.Keys) {
        $path = Join-Path $engine $name
        if (!(Test-Path -LiteralPath $path)) {
            Invoke-WebRequest -UseBasicParsing "https://raw.githubusercontent.com/dkaraush/tinyasr/$revision/models/$name" -OutFile "$path.download"
            if ((Get-FileHash -LiteralPath "$path.download").Hash -ne $models[$name]) {
                throw "Invalid checksum for $name"
            }
            Move-Item -LiteralPath "$path.download" -Destination $path
        }
        if ((Get-FileHash -LiteralPath $path).Hash -ne $models[$name]) {
            throw "Invalid checksum for $path"
        }
    }

    & "$PSScriptRoot/MakeIcon.ps1" -OutputPath 'dist/Diktator.ico'
    & $Rustc --edition 2024 --target x86_64-pc-windows-msvc --crate-name tinyasr --crate-type cdylib `
        --cfg 'feature=\"std\"' --cfg 'feature=\"c-api\"' -C opt-level=3 -C panic=abort `
        -C target-feature=+crt-static -C strip=symbols -C codegen-units=1 `
        -o 'dist/tinyasr.dll' 'third_party/tinyasr/src\lib.rs'
    if ($LASTEXITCODE) { throw 'tinyasr.dll build failed' }
    Copy-Item dist/tinyasr.dll (Join-Path $out "tinyasr.dll") -Force

    $framework = Join-Path $env:SystemRoot 'Microsoft.NET/Framework64/v4.0.30319'
    & "$framework/csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /r:System.Web.Extensions.dll `
        "/lib:$framework/WPF" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll `
        /win32icon:dist\Diktator.ico "/out:$out\Diktator.exe" src\Dictation.cs src\NativeAsr.cs src\Profiles.cs
    if ($LASTEXITCODE) { throw 'Diktator.exe build failed' }

    Copy-Item README.md,LICENSE,THIRD-PARTY.md,third_party/LICENSE-Silero.txt $out -Force
    Compress-Archive -LiteralPath $out -DestinationPath 'dist/Diktator-0.1.1-win64.zip' -Force
} finally {
    Pop-Location
}


