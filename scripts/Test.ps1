param([string]$BuildDirectory = "$PSScriptRoot/../dist/Diktator")
$ErrorActionPreference="Stop"
$root=Split-Path $PSScriptRoot
$build=(Resolve-Path $BuildDirectory).Path
$scratch=Join-Path $env:TEMP ("Diktator-test-"+[guid]::NewGuid())
New-Item -ItemType Directory $scratch | Out-Null
Copy-Item "$build/tinyasr.dll","$build/engine" $scratch -Recurse
Push-Location $scratch
try {

$compiler="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo /target:exe /platform:x64 /optimize+ /r:System.Web.Extensions.dll /out:TestNative.exe "$root\tests\Smoke.cs" "$root\src\NativeAsr.cs"
if($LASTEXITCODE){throw "Compilation failed"}
Add-Type -AssemblyName System.Speech
$s=New-Object System.Speech.Synthesis.SpeechSynthesizer
$s.SelectVoice('Microsoft Irina Desktop')
$b=New-Object System.IO.MemoryStream
$s.SetOutputToAudioStream($b,(New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,16,1)))
$s.Speak('Привет, это проверка голосового ввода на домашнем компьютере. Сегодня хорошая погода.')
$s.Dispose()
[Convert]::ToBase64String($b.ToArray()) | .\TestNative.exe
if($LASTEXITCODE){throw "ASR failed"}
& $compiler /nologo /target:exe /platform:x64 /optimize+ /r:System.Web.Extensions.dll /lib:"$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\WPF" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll /main:CapsTests /out:TestUI.exe "$root\tests\CapsTests.cs" "$root\src\NativeAsr.cs" "$root\src\Dictation.cs" "$root\src\Profiles.cs"
if($LASTEXITCODE){throw "Compilation failed"}
.\TestUI.exe
if($LASTEXITCODE){throw "UI tests failed"}
} finally { Pop-Location }
