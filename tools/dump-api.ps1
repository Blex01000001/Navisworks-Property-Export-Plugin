# Dump the members of the Navisworks API types this plugin uses, so they can be
# checked offline when csc reports "does not contain a definition for ...".
# Usage (PowerShell):
#   powershell -ExecutionPolicy Bypass -File tools\dump-api.ps1
#   powershell -ExecutionPolicy Bypass -File tools\dump-api.ps1 -NavisDir "D:\Navis"
# Output: api-members.txt next to this script. Read-only; touches no network.
param([string]$NavisDir = "C:\Program Files\Autodesk\Navisworks Simulate 2023")

$dll = Join-Path $NavisDir "Autodesk.Navisworks.Api.dll"
if (-not (Test-Path $dll)) { Write-Host "Not found: $dll"; exit 1 }

# Let the loader find Navisworks' dependent DLLs
$handler = [System.ResolveEventHandler]{
    param($sender, $e)
    $name = (New-Object System.Reflection.AssemblyName($e.Name)).Name + ".dll"
    $p = Join-Path $NavisDir $name
    if (Test-Path $p) { return [System.Reflection.Assembly]::LoadFrom($p) }
    return $null
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($handler)

$asm = [System.Reflection.Assembly]::LoadFrom($dll)
$out = Join-Path $PSScriptRoot "api-members.txt"
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add("Assembly: " + $asm.FullName)

$types = @(
  "Autodesk.Navisworks.Api.ModelItem",
  "Autodesk.Navisworks.Api.PropertyCategory",
  "Autodesk.Navisworks.Api.DataProperty",
  "Autodesk.Navisworks.Api.VariantData",
  "Autodesk.Navisworks.Api.VariantDataType",
  "Autodesk.Navisworks.Api.NamedConstant",
  "Autodesk.Navisworks.Api.BoundingBox3D",
  "Autodesk.Navisworks.Api.Document",
  "Autodesk.Navisworks.Api.Units",
  "Autodesk.Navisworks.Api.Plugins.PluginAttribute",
  "Autodesk.Navisworks.Api.Plugins.AddInPluginAttribute",
  "Autodesk.Navisworks.Api.Plugins.AddInPlugin",
  "Autodesk.Navisworks.Api.Plugins.AddInLocation"
)
foreach ($n in $types) {
    $lines.Add("")
    $lines.Add("=== $n ===")
    $t = $asm.GetType($n)
    if ($t -eq $null) { $lines.Add("(type not found)"); continue }
    if ($t.IsEnum) { $lines.Add(([Enum]::GetNames($t) -join ", ")); continue }
    try {
        $t.GetMembers() | Sort-Object MemberType, Name | ForEach-Object { $lines.Add("{0,-12} {1}" -f $_.MemberType, $_) }
    } catch { $lines.Add("(failed: " + $_.Exception.Message + ")") }
}
$lines | Out-File -FilePath $out -Encoding UTF8
Write-Host "Wrote $out"
