param([string]$Path = "$PSScriptRoot\CustomOS.exe")
$ErrorActionPreference = 'Stop'
$file = Get-Item -LiteralPath $Path
$version = [Reflection.AssemblyName]::GetAssemblyName($file.FullName).Version
$payload = "$version $((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash)"
Add-Type -AssemblyName System.Security
$keyPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'CustomOS-signing.dpapi'
$rsa = [System.Security.Cryptography.RSACryptoServiceProvider]::new(3072)
$rsa.PersistKeyInCsp = $false
try {
 $rsa.ImportCspBlob([Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($keyPath),$null,'CurrentUser'))
 if ($rsa.ToXmlString($false) -cne (Get-Content -LiteralPath "$PSScriptRoot\Release.pub" -Raw).Trim()) { throw "Signing key mismatch" }
 $signature = $rsa.SignData([Text.Encoding]::ASCII.GetBytes($payload),'SHA256')
 $manifest = "$payload $([Convert]::ToBase64String($signature))"
 Set-Content -LiteralPath (Join-Path $file.DirectoryName 'release.txt') -Value $manifest -Encoding ASCII
} finally { $rsa.Dispose() }
