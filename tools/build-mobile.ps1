param(
    [ValidateSet('Android', 'iOS')]
    [string]$Target = 'Android'
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$editor = 'C:\Program Files\Unity\Hub\Editor\6000.3.11f1\Editor\Unity.exe'
if (-not (Test-Path -LiteralPath $editor)) {
    throw "Unity 6000.3.11f1 was not found: $editor"
}
$temporaryDrive = $null
$unityProjectRoot = $projectRoot
if ($projectRoot -match '[^\x00-\x7F]') {
    foreach ($drive in @('Z:', 'Y:', 'X:', 'W:', 'V:', 'U:', 'T:')) {
        if (-not (Test-Path -LiteralPath ($drive + '\'))) {
            & subst.exe $drive $projectRoot
            if ($LASTEXITCODE -eq 0) {
                $temporaryDrive = $drive
                $unityProjectRoot = $drive + '\'
                break
            }
        }
    }

    if ($null -eq $temporaryDrive) {
        throw 'Could not allocate a temporary ASCII drive for the Unity project.'
    }
}

$outputRoot = Join-Path $projectRoot 'Builds'
$unityOutputRoot = Join-Path $unityProjectRoot 'Builds'
New-Item -ItemType Directory -Path $outputRoot -Force | Out-Null
$method = if ($Target -eq 'Android') { 'MobileBuild.Android' } else { 'MobileBuild.IOS' }
$log = Join-Path $outputRoot ("build-" + $Target.ToLowerInvariant() + ".log")
$projectArgument = if ($unityProjectRoot.EndsWith('\')) { $unityProjectRoot + '.' } else { $unityProjectRoot }
try {
    foreach ($phase in @('MobileBuild.Configure', $method)) {
        $phaseLog = if ($phase -eq 'MobileBuild.Configure') {
            Join-Path $unityOutputRoot ("prepare-" + $Target.ToLowerInvariant() + ".log")
        } else {
            Join-Path $unityOutputRoot ("build-" + $Target.ToLowerInvariant() + ".log")
        }
        $arguments = "-batchmode -quit -projectPath `"$projectArgument`" -buildTarget $Target -executeMethod $phase -logFile `"$phaseLog`""
        $process = Start-Process -FilePath $editor -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
        if ($process.ExitCode -ne 0) {
            throw "Unity build failed with exit code $($process.ExitCode). See $phaseLog"
        }
    }
} finally {
    if ($null -ne $temporaryDrive) {
        & subst.exe $temporaryDrive /D
    }
}
Write-Output "Build completed. Log: $log"
