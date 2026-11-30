param(
    [switch]$RunTests,
    [switch]$Package,
    [switch]$Launch
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$pkgDir = Join-Path $root "packages"
$buildDir = Join-Path $root "build"
New-Item -ItemType Directory -Force -Path $pkgDir, $buildDir | Out-Null

# 1. Restore Microsoft.Web.WebView2 if needed
$wv2Ver = "1.0.4370.26"
$wv2Dir = Join-Path $pkgDir "Microsoft.Web.WebView2.$wv2Ver"
if (!(Test-Path $wv2Dir)) {
    Write-Host "Restoring Microsoft.Web.WebView2 $wv2Ver..."
    $zip = Join-Path $pkgDir "wv2.zip"
    curl.exe -sL "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$wv2Ver/microsoft.web.webview2.$wv2Ver.nupkg" -o $zip
    Expand-Archive -Path $zip -DestinationPath $wv2Dir -Force
    Remove-Item $zip -Force
}

# 2. Restore Microsoft.Net.Compilers.Toolset (Roslyn C# compiler) if needed
$roslynVer = "4.11.0"
$roslynDir = Join-Path $pkgDir "Microsoft.Net.Compilers.Toolset.$roslynVer"
if (!(Test-Path $roslynDir)) {
    Write-Host "Restoring Microsoft.Net.Compilers.Toolset $roslynVer..."
    $zip = Join-Path $pkgDir "roslyn.zip"
    curl.exe -sL "https://api.nuget.org/v3-flatcontainer/microsoft.net.compilers.toolset/$roslynVer/microsoft.net.compilers.toolset.$roslynVer.nupkg" -o $zip
    Expand-Archive -Path $zip -DestinationPath $roslynDir -Force
    Remove-Item $zip -Force
}

$csc = Join-Path $roslynDir "tasks\net472\csc.exe"
$netRef = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpfRef = Join-Path $netRef "WPF"
$wv2Lib = Join-Path $wv2Dir "lib\net462"
$wv2Native = Join-Path $wv2Dir "runtimes\win-x64\native\WebView2Loader.dll"

$refs = @(
    "$netRef\mscorlib.dll",
    "$netRef\System.dll",
    "$netRef\System.Core.dll",
    "$netRef\System.Drawing.dll",
    "$netRef\System.Net.Http.dll",
    "$netRef\System.Security.dll",
    "$netRef\System.Web.Extensions.dll",
    "$netRef\System.Windows.Forms.dll",
    "$netRef\System.Xaml.dll",
    "$netRef\System.Xml.dll",
    "$netRef\System.Xml.Linq.dll",
    "$wpfRef\WindowsBase.dll",
    "$wpfRef\PresentationCore.dll",
    "$wpfRef\PresentationFramework.dll",
    "$wv2Lib\Microsoft.Web.WebView2.Core.dll",
    "$wv2Lib\Microsoft.Web.WebView2.Wpf.dll"
)
$refArgs = $refs | ForEach-Object { "-r:$_" }

$srcFiles = Get-ChildItem -Path (Join-Path $root "src") -Recurse -Filter "*.cs" | ForEach-Object { $_.FullName }
$manifest = Join-Path $root "src\app.manifest"
$ico = Join-Path $root "assets\sift.ico"
$exeOut = Join-Path $buildDir "Sift.exe"
$cscArgs = @("-nologo", "-langversion:latest", "-optimize+", "-target:winexe", "-platform:x64", "-win32manifest:$manifest")
if (Test-Path $ico) { $cscArgs += "-win32icon:$ico" }
$cscArgs += $refArgs
$cscArgs += "-out:$exeOut"

Write-Host "Building Sift.exe..."
& $csc @cscArgs @srcFiles
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }

Copy-Item "$wv2Lib\Microsoft.Web.WebView2.Core.dll" $buildDir -Force
Copy-Item "$wv2Lib\Microsoft.Web.WebView2.Wpf.dll" $buildDir -Force
Copy-Item $wv2Native $buildDir -Force

$totalBytes = (Get-ChildItem $buildDir -File | Measure-Object -Property Length -Sum).Sum
Write-Host ("Built successfully: {0} ({1:N2} MB total runtime footprint)" -f $exeOut, ($totalBytes / 1MB))

if ($RunTests) {
    $testDir = Join-Path $root "build-tests"
    New-Item -ItemType Directory -Force -Path $testDir | Out-Null
    Copy-Item "$wv2Lib\Microsoft.Web.WebView2.Core.dll" $testDir -Force
    Copy-Item "$wv2Lib\Microsoft.Web.WebView2.Wpf.dll" $testDir -Force
    Copy-Item $wv2Native $testDir -Force

    $coreSrc = @(
        (Join-Path $root "src\Models\BrowserModels.cs"),
        (Join-Path $root "src\Models\JsonStore.cs"),
        (Join-Path $root "src\Core\AddressParser.cs"),
        (Join-Path $root "src\Core\SearchEngines.cs"),
        (Join-Path $root "src\Core\CleanLinks.cs"),
        (Join-Path $root "src\Core\Design.cs"),
        (Join-Path $root "src\Core\ShieldBlocker.cs"),
        (Join-Path $root "src\Core\CurtainHider.cs"),
        (Join-Path $root "src\Core\ReaderMode.cs"),
        (Join-Path $root "src\Core\DuskMode.cs"),
        (Join-Path $root "src\Core\SiteStylesManager.cs"),
        (Join-Path $root "src\Core\LiveFoldersService.cs"),
        (Join-Path $root "src\Core\ImporterService.cs"),
        (Join-Path $root "src\Core\FolderSyncService.cs"),
        (Join-Path $root "src\Core\TranslateService.cs"),
        (Join-Path $root "src\Core\WindowsAuth.cs"),
        (Join-Path $root "src\Core\Motion.cs"),
        (Join-Path $root "src\Core\AgentControlServer.cs"),
        (Join-Path $root "src\Core\PageHelpers.cs"),
        (Join-Path $root "src\Core\ExtensionsHub.cs"),
        (Join-Path $root "src\Core\UpdaterService.cs"),
        (Join-Path $root "src\Core\BrowserManager.cs"),
        (Join-Path $root "tests\SiftTests.cs")
    )
    $testExe = Join-Path $testDir "SiftTests.exe"
    Write-Host "Building SiftTests.exe..."
    & $csc -nologo -langversion:latest -target:exe -platform:x64 @refArgs -out:$testExe @coreSrc
    if ($LASTEXITCODE -ne 0) { throw "Test build failed with exit code $LASTEXITCODE" }
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw "Tests failed with exit code $LASTEXITCODE" }
}

if ($Package) {
    $distDir = Join-Path $root "dist"
    $stageDir = Join-Path $distDir "stage"
    if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $distDir, $stageDir | Out-Null

    Copy-Item "$buildDir\*" $stageDir -Force
    if (Test-Path (Join-Path $root "LICENSE")) { Copy-Item (Join-Path $root "LICENSE") $stageDir -Force }
    if (Test-Path (Join-Path $root "README.md")) { Copy-Item (Join-Path $root "README.md") $stageDir -Force }

    $zipOut = Join-Path $distDir "Sift-win-x64-portable.zip"
    if (Test-Path $zipOut) { Remove-Item $zipOut -Force }
    Compress-Archive -Path "$stageDir\*" -DestinationPath $zipOut -CompressionLevel Optimal
    Remove-Item $stageDir -Recurse -Force

    $setupSrc = Join-Path $root "installer\SiftSetup.cs"
    $setupOut = Join-Path $distDir "Sift-Setup-win-x64.exe"
    $setupRefs = @(
        "-r:$netRef\mscorlib.dll",
        "-r:$netRef\System.dll",
        "-r:$netRef\System.Core.dll",
        "-r:$netRef\Microsoft.CSharp.dll",
        "-r:$netRef\System.IO.Compression.dll",
        "-r:$netRef\System.IO.Compression.FileSystem.dll",
        "-r:$wpfRef\PresentationFramework.dll",
        "-r:$wpfRef\WindowsBase.dll"
    )
    $setupArgs = @("-nologo", "-langversion:latest", "-optimize+", "-target:winexe", "-platform:x64")
    if (Test-Path $ico) { $setupArgs += "-win32icon:$ico" }
    $setupArgs += $setupRefs
    $setupArgs += "-resource:$zipOut,SiftPayload.zip"
    $setupArgs += "-out:$setupOut"
    Write-Host "Building one-click installer Sift-Setup-win-x64.exe..."
    & $csc @setupArgs $setupSrc
    if ($LASTEXITCODE -ne 0) { throw "Installer build failed with exit code $LASTEXITCODE" }

    $zipMb = (Get-Item $zipOut).Length / 1KB
    $exeMb = (Get-Item $setupOut).Length / 1KB
    Write-Host ("Packaged: {0} ({1:N0} KB) & {2} ({3:N0} KB)" -f $zipOut, $zipMb, $setupOut, $exeMb)
}

if ($Launch) {
    Start-Process $exeOut
}
