#requires -Version 5.1
<#
.SYNOPSIS
Rebuilds the published files of the Rust, Go and C++ sample programs.
.DESCRIPTION
The output is what each toolchain ships for a release: one .exe for Rust and Go, an .exe with
a .dll for C++. The sample server packs it as an update package. Nothing here needs .NET.
Cross-compiling to linux-x64 needs the Rust target: rustup target add x86_64-unknown-linux-musl
.EXAMPLE
./build.ps1
Builds for Windows into published/win-x64.
.EXAMPLE
./build.ps1 -Rid linux-x64
Cross-compiles into published/linux-x64.
#>
param(
    [ValidateSet('win-x64', 'linux-x64')]
    [string] $Rid = 'win-x64',
    [string] $Cargo = 'cargo',
    [string] $Go = 'go',
    # Empty: zig on PATH, else the ziglang pip package (python -m ziglang).
    [string] $Zig,
    [string] $Output
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Run build.sh on this host.' }
$root = $PSScriptRoot
$windows = $Rid -eq 'win-x64'
$exe = if ($windows) { '.exe' } else { '' }
$versions = '1.0.0.0', '2.0.0.0'
if (-not $Output) { $Output = Join-Path $root "published/$Rid" }
# Intermediates (PDB files, import libraries, Cargo output) stay out of the repository.
$work = Join-Path ([IO.Path]::GetTempPath()) "generalupdate-samples-native/$Rid"

function Resolve-Tool($Name, $Path) {
    if (Get-Command $Path -ErrorAction SilentlyContinue) { return (Get-Command $Path).Source }
    throw "$Name was not found. Install it or pass its path with -$Name."
}

# Sets process environment variables for the duration of one native call.
function Use-Environment($Values, [scriptblock] $Call) {
    $saved = @{}
    foreach ($key in $Values.Keys) {
        $saved[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
        [Environment]::SetEnvironmentVariable($key, $Values[$key], 'Process')
    }
    try { & $Call }
    finally {
        foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key], 'Process') }
    }
}

# publish <source> <path relative to published/<rid>>: collected in the work directory first.
function Publish($Source, $Relative) {
    $file = Join-Path $stage $Relative
    New-Item -ItemType Directory -Path (Split-Path $file) -Force | Out-Null
    Copy-Item $Source $file
}

function Invoke-Zig {
    if ($zig) { & $zig c++ @args } else { python -m ziglang c++ @args }
    if ($LASTEXITCODE -ne 0) { throw "zig c++ failed with exit code $LASTEXITCODE." }
}

$cargo = Resolve-Tool Cargo $Cargo
$go = Resolve-Tool Go $Go
$zig = if ($Zig) { Resolve-Tool Zig $Zig }
       elseif (Get-Command zig -ErrorAction SilentlyContinue) { (Get-Command zig).Source }
       else { $null }

# Everything is built into the work directory first. The output is replaced only at the end, so
# that a failed build leaves the previous release in place.
$stage = Join-Path $work 'stage'
if (Test-Path $stage) { Remove-Item $stage -Recurse }
New-Item -ItemType Directory -Path $stage -Force | Out-Null

# -- Rust: cargo build --release ---------------------------------------------------
# The host toolchain links for Windows. linux-x64 targets musl so the result is one static
# file without a libc version requirement; zig drives that linker, so rustc leaves the start
# files to it instead of adding its own.
$rust = 'build', '--release', '--offline', '--manifest-path', (Join-Path $root 'rust/Cargo.toml'), '--target-dir', (Join-Path $work 'rust')
$variables = @{}
$rustDirectory = Join-Path $work 'rust/release'
if ($windows) {
    # The output is committed, so two builds of the same sources have to be identical. The GNU
    # linker stamps a PE file with the time of day, and Go embeds the revision of the checkout
    # (-buildvcs=false below).
    $variables['CARGO_TARGET_X86_64_PC_WINDOWS_GNU_RUSTFLAGS'] = '-C link-arg=-Wl,--no-insert-timestamp'
}
if (-not $windows) {
    $linker = Join-Path $work 'zig-cc.cmd'
    $cc = if ($zig) { "`"$zig`" cc" } else { 'python -m ziglang cc' }
    "@echo off`r`n$cc -target x86_64-linux-musl %*`r`n" | Set-Content $linker -Encoding ASCII
    $rust += '--target', 'x86_64-unknown-linux-musl'
    $variables['CARGO_TARGET_X86_64_UNKNOWN_LINUX_MUSL_LINKER'] = $linker
    $variables['CARGO_TARGET_X86_64_UNKNOWN_LINUX_MUSL_RUSTFLAGS'] = '-C link-self-contained=no'
    $rustDirectory = Join-Path $work 'rust/x86_64-unknown-linux-musl/release'
}
foreach ($version in $versions) {
    $variables['APP_VERSION'] = $version
    Use-Environment $variables {
        & $cargo @rust
        if ($LASTEXITCODE -ne 0) { throw "cargo failed with exit code $LASTEXITCODE." }
    }
    Publish (Join-Path $rustDirectory "rust-app$exe") "rust/$version/rust-app$exe"
}

# -- Go: go build ------------------------------------------------------------------
$variables = @{
    GOOS = $(if ($windows) { 'windows' } else { 'linux' }); GOARCH = 'amd64'; CGO_ENABLED = '0'; GOTOOLCHAIN = 'local'
}
Use-Environment $variables {
    foreach ($version in $versions) {
        # -H windowsgui: a program without a console. Relaunching it from the updater must not open one.
        $flags = "-s -w -X main.version=$version" + $(if ($windows) { ' -H windowsgui' } else { '' })
        $file = Join-Path $work "go-app$exe"
        & $go -C (Join-Path $root 'go') build -buildvcs=false -trimpath -ldflags $flags -o $file .
        if ($LASTEXITCODE -ne 0) { throw "go build failed with exit code $LASTEXITCODE." }
        Publish $file "go/$version/go-app$exe"
    }
}

# -- C++: zig c++ (clang) ----------------------------------------------------------
# -s strips the debug reference as well: its hash changed with the spelling of the paths, so two
# scripts building the same sources produced different files.
$common = '-std=c++17', '-O2', '-g0', '-s', '-ffunction-sections', '-fdata-sections', '-Wl,--gc-sections'
if (-not $windows) { $common += '-target', 'x86_64-linux-gnu' }
$library = if ($windows) { 'cpp-core.dll' } else { 'libcpp-core.so' }
foreach ($version in $versions) {
    $directory = Join-Path $work "cpp/$version"
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    $libraryOptions = '-shared', '-fPIC', '-fvisibility=hidden', '-DCPP_CORE_EXPORTS', "-DCORE_VERSION=$version"
    # -lcpp-core links against the library built in $directory.
    $applicationOptions = @("-DAPP_VERSION=$version", "-L$directory")
    if ($windows) {
        # --subsystem windows: the same as -H windowsgui above.
        $applicationOptions += '-Wl,--subsystem,windows'
    }
    else {
        # rpath $ORIGIN: the executable finds its library next to itself.
        $applicationOptions += '-Wl,-rpath,$ORIGIN'
    }
    Invoke-Zig @common @libraryOptions -o (Join-Path $directory $library) (Join-Path $root 'cpp/core/core.cpp')
    Invoke-Zig @common @applicationOptions (Join-Path $root 'cpp/main.cpp') `
        -lcpp-core -o (Join-Path $directory "cpp-app$exe")
    Publish (Join-Path $directory $library) "cpp/$version/$library"
    Publish (Join-Path $directory "cpp-app$exe") "cpp/$version/cpp-app$exe"
}

if (Test-Path $Output) { Remove-Item $Output -Recurse }
New-Item -ItemType Directory -Path $Output -Force | Out-Null
Copy-Item -Path (Join-Path $stage '*') -Destination $Output -Recurse -Force

Write-Host "Published to $Output"
[IO.Directory]::EnumerateFiles($Output, '*', [IO.SearchOption]::AllDirectories) | ForEach-Object {
    $relative = $_.Substring($Output.Length + 1)
    '{0,10:N0} B  {1}' -f ([IO.FileInfo]$_).Length, $relative
}
