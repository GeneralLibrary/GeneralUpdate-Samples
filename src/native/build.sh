#!/usr/bin/env bash
# Rebuilds the published files of the Rust, Go and C++ sample programs; build.ps1 is the Windows
# counterpart. The output is what each toolchain ships for a release: one executable for Rust
# and Go, an executable with a shared library for C++. Nothing here needs .NET.
#
#   ./build.sh            builds for the running operating system into published/
#   ./build.sh linux-x64  the same, written out
#
# Each host builds for itself: linux-x64 on Linux, win-x64 on Windows. The other RID comes from
# build.ps1 on Windows, which cross-compiles linux-x64 as well.
#
# Needs cargo, go and zig on PATH, or the ziglang pip package. Cross-compiling to linux-x64
# needs the Rust target: rustup target add x86_64-unknown-linux-musl
set -euo pipefail

root=$(cd "$(dirname "$0")" && pwd)
rid=${1:-}
if [ -z "$rid" ]; then
  case "$(uname -s)" in MINGW* | MSYS* | CYGWIN*) rid=win-x64 ;; *) rid=linux-x64 ;; esac
fi
case "$rid" in
  win-x64 | linux-x64) ;;
  *) echo "Unknown RID: $rid" >&2; exit 2 ;;
esac
case "$(uname -s)" in
  MINGW* | MSYS* | CYGWIN*)
    # The musl linker below is a shell script, which Windows cannot execute.
    [ "$rid" = linux-x64 ] && { echo "Cross-compiling from Windows needs build.ps1: ./build.ps1 -Rid linux-x64" >&2; exit 2; } ;;
  *)
    # Nothing here targets Windows: the Rust build follows the host and the linkers follow suit.
    [ "$rid" = win-x64 ] && { echo "Building win-x64 needs build.ps1 on Windows." >&2; exit 2; } ;;
esac
exe=
[ "$rid" = win-x64 ] && exe=.exe
output="$root/published/$rid"
versions=(1.0.0.0 2.0.0.0)
# Intermediates (Cargo output, import libraries) stay out of the repository.
work="${TMPDIR:-/tmp}/generalupdate-samples-native/$rid"
# Native tools need Windows paths when this runs from an MSYS shell.
work=$(cygpath -m "$work" 2>/dev/null || echo "$work")

for tool in cargo go; do
  command -v "$tool" > /dev/null || { echo "$tool was not found. Install it and put it on PATH." >&2; exit 1; }
done
if command -v zig > /dev/null; then zig="zig"; else zig="python -m ziglang"; fi

# Everything is built into the work directory first. published/<rid> is replaced only at the end,
# so that a failed build leaves the previous release in place.
stage="$work/stage"
rm -rf "$stage"
mkdir -p "$stage"
# publish <source> <path relative to published/<rid>>
publish() {
  mkdir -p "$(dirname "$stage/$2")"
  cp "$1" "$stage/$2"
}

# -- Rust: cargo build --release ---------------------------------------------------
# The host toolchain links for Windows. linux-x64 targets musl so the result is one static
# file without a libc version requirement; zig drives that linker, so rustc leaves the start
# files to it instead of adding its own.
rust=(build --release --offline --manifest-path "$root/rust/Cargo.toml" --target-dir "$work/rust")
rust_directory="$work/rust/release"
if [ "$rid" = linux-x64 ]; then
  linker="$work/zig-cc"
  printf '#!/usr/bin/env bash\nexec %s cc -target x86_64-linux-musl "$@"\n' "$zig" > "$linker"
  chmod +x "$linker"
  rust+=(--target x86_64-unknown-linux-musl)
  export CARGO_TARGET_X86_64_UNKNOWN_LINUX_MUSL_LINKER="$linker"
  export CARGO_TARGET_X86_64_UNKNOWN_LINUX_MUSL_RUSTFLAGS='-C link-self-contained=no'
  rust_directory="$work/rust/x86_64-unknown-linux-musl/release"
else
  # The output is committed, so two builds of the same sources have to be identical. The GNU
  # linker stamps a PE file with the time of day; Go embeds the revision of the checkout, which
  # -buildvcs=false below leaves out.
  export CARGO_TARGET_X86_64_PC_WINDOWS_GNU_RUSTFLAGS='-C link-arg=-Wl,--no-insert-timestamp'
fi
for version in "${versions[@]}"; do
  APP_VERSION="$version" cargo "${rust[@]}"
  publish "$rust_directory/rust-app$exe" "rust/$version/rust-app$exe"
done

# -- Go: go build ------------------------------------------------------------------
export GOARCH=amd64 CGO_ENABLED=0 GOTOOLCHAIN=local
if [ "$rid" = win-x64 ]; then export GOOS=windows; gui=' -H windowsgui'; else export GOOS=linux; gui=''; fi
for version in "${versions[@]}"; do
  # -H windowsgui: a program without a console. Relaunching it from the updater must not open one.
  go -C "$root/go" build -buildvcs=false -trimpath -ldflags "-s -w -X main.version=$version$gui" -o "$work/go-app$exe" .
  publish "$work/go-app$exe" "go/$version/go-app$exe"
done

# -- C++: zig c++ (clang) ----------------------------------------------------------
# -s strips the debug reference as well: its hash changed with the spelling of the paths, so two
# scripts building the same sources produced different files.
common=(-std=c++17 -O2 -g0 -s -ffunction-sections -fdata-sections -Wl,--gc-sections)
if [ "$rid" = win-x64 ]; then library=cpp-core.dll; else common+=(-target x86_64-linux-gnu); library=libcpp-core.so; fi
for version in "${versions[@]}"; do
  directory="$work/cpp/$version"
  mkdir -p "$directory"
  $zig c++ "${common[@]}" -shared -fPIC -fvisibility=hidden -DCPP_CORE_EXPORTS "-DCORE_VERSION=$version" \
    -o "$directory/$library" "$root/cpp/core/core.cpp"
  # -lcpp-core links against the library built in $directory.
  options=("-DAPP_VERSION=$version" "-L$directory")
  if [ "$rid" = win-x64 ]; then
    # --subsystem windows: the same as -H windowsgui above.
    options+=(-Wl,--subsystem,windows)
  else
    # rpath $ORIGIN: the executable finds its library next to itself.
    options+=('-Wl,-rpath,$ORIGIN')
  fi
  $zig c++ "${common[@]}" "${options[@]}" "$root/cpp/main.cpp" -lcpp-core -o "$directory/cpp-app$exe"
  publish "$directory/$library" "cpp/$version/$library"
  publish "$directory/cpp-app$exe" "cpp/$version/cpp-app$exe"
done

rm -rf "$output"
mkdir -p "$output"
cp -R "$stage/." "$output/"

echo "Published to $output"
cd "$output"
find . -type f | sort | while read -r file; do
  printf '%10d B  %s\n' "$(wc -c < "$file")" "${file#./}"
done
