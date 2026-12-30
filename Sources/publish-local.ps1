$ErrorActionPreference="Stop"
$root=Split-Path $PSScriptRoot
$exe=Join-Path $root "Pseudo.exe"
$version=[Reflection.AssemblyName]::GetAssemblyName($exe).Version.ToString()
$payload=[IO.MemoryStream]::new()
$writer=[IO.BinaryWriter]::new($payload)
$writer.Write($version)
$app=[IO.File]::ReadAllBytes($exe)
$writer.Write([int]$app.Length)
$writer.Write($app)
$python=Join-Path $root ".venv\Scripts\python.exe"
$bundle = & $python -I -B (Join-Path $PSScriptRoot "bundle.py")
if($LASTEXITCODE -ne 0 -or !$bundle){throw "Échec de préparation du module bot"}
$writer.Write([Convert]::FromBase64String(($bundle -join "")))
$writer.Flush()
$params=[Security.Cryptography.CspParameters]::new(24)
$params.KeyContainerName="Multitool-04052010-Release-v1"
$params.Flags=[Security.Cryptography.CspProviderFlags]::UseExistingKey
$key=[Security.Cryptography.RSACryptoServiceProvider]::new($params)
if($key.ToXmlString($false) -ne (Get-Content (Join-Path $PSScriptRoot "release-public.xml") -Raw).Trim()){throw "Clé de signature incorrecte"}
$bytes=$payload.ToArray()
$sig=$key.SignData($bytes,"SHA256")
$out=Join-Path $root "Mises-a-jour"
[IO.Directory]::CreateDirectory($out) | Out-Null
[IO.File]::WriteAllBytes((Join-Path $out "latest.0405"),[byte[]]($sig+$bytes))
$key.Dispose()
$writer.Dispose()
