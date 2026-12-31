#!/usr/bin/env bash
# Makes Roundhouse's packages, with Velopack, in dist/roundhouse: ./package.sh [system...]
#
# A system is osx-arm64, osx-x64, linux-x64, linux-arm64, win-x64, or win-arm64. With none, it makes all of them that this computer can:
# macOS' can only be made on a Mac. Nothing is signed with a certificate, so macOS and Windows warn before opening one.
set -euo pipefail
cd "$(dirname "$0")"
here=$PWD root=$(cd ../.. && pwd)
project=$root/src/Rhodium.Roundhouse
out=$root/dist/roundhouse

is_mac=false
[ "$(uname)" = Darwin ] && is_mac=true
systems=("$@")
if [ ${#systems[@]} -eq 0 ]; then
    systems=(linux-x64 linux-arm64 win-x64 win-arm64)
    if $is_mac; then systems=(osx-arm64 osx-x64 "${systems[@]}"); fi
fi
for system in "${systems[@]}"; do
    case $system in
        win-x64 | win-arm64) ;;
        linux-x64 | linux-arm64) command -v mksquashfs >/dev/null ||
            { echo "$system needs mksquashfs, which is in squashfs-tools, or squashfs in Homebrew." >&2; exit 1; } ;;
        osx-arm64 | osx-x64) $is_mac || { echo "$system can only be made on a Mac." >&2; exit 1; } ;;
        *) echo "There's no system called $system. They are osx-arm64, osx-x64, linux-x64, linux-arm64, win-x64, and win-arm64." >&2; exit 1 ;;
    esac
done

dotnet tool restore >/dev/null
packages=$(dotnet nuget locals global-packages --list | sed 's/^[^:]*: //')
packages=${packages%/}

property() { dotnet msbuild "$project" -t:GitVersion -getProperty:"$1"; }
dotnet restore "$project" -v quiet
version=$(property GitSemVerMajor).$(property GitSemVerMinor).$(property GitSemVerPatch)
[ "$(property GitIsDirty)" = 0 ] || version=$version-modified

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir -p "$out"

if $is_mac; then
    # A Mac's icon is every size in one file, made from the one picture.
    mkdir "$work/Roundhouse.iconset"
    for size in 16 32 128 256; do
        sips -z $size $size "$project/Assets/Roundhouse.png" --out "$work/Roundhouse.iconset/icon_${size}x$size.png" >/dev/null
        sips -z $((size * 2)) $((size * 2)) "$project/Assets/Roundhouse.png" --out "$work/Roundhouse.iconset/icon_${size}x$size@2x.png" >/dev/null
    done
    iconutil -c icns "$work/Roundhouse.iconset" -o "$work/Roundhouse.icns"
fi

# The folder of a NuGet package Roundhouse was built with, so its licence is the one for that version.
package() { echo "$packages/$1/$(sed -n "s|^ *\"$1/\([^\"]*\)\": {.*|\1|Ip" "$project/obj/project.assets.json" | head -1)"; }

licences() {
    mkdir -p "$1"
    cp "$here/Licences.txt" "$1/"
    cp "$root/LICENSE" "$1/Roundhouse.txt"
    cp "$(package skiasharp)/LICENSE.txt" "$1/SkiaSharp-LICENSE.txt"
    cp "$(package skiasharp.nativeassets.linux)/THIRD-PARTY-NOTICES.txt" "$1/SkiaSharp-THIRD-PARTY-NOTICES.txt"
    cp "$(package harfbuzzsharp)/LICENSE.txt" "$1/HarfBuzzSharp-LICENSE.txt"
    cp "$(package avalonia.angle.windows.natives)/LICENSE" "$1/Angle-LICENSE"
    cp "$(package cosmos.executable.lua)/LICENSE.txt" "$1/Lua-LICENSE.txt"
    cp "$(package cosmos.executable.lua)/THIRD-PARTY-NOTICES.txt" "$1/Lua-THIRD-PARTY-NOTICES.txt"
    local runtime
    runtime=$(ls -d "$packages/microsoft.netcore.app.runtime.$2"/* | sort -V | tail -1)
    cp "$runtime/LICENSE.TXT" "$1/DotNet-LICENSE.TXT"
    cp "$runtime/THIRD-PARTY-NOTICES.TXT" "$1/DotNet-THIRD-PARTY-NOTICES.TXT"
}

pack() {
    local system=$1 log=$work/$1.log
    local options=(--packId Rhodium.Roundhouse --packVersion "$version" --packTitle Roundhouse --packAuthors "Tony Bark"
        --packDir "$work/$system" --outputDir "$work/packed-$system" --runtime "$system" --channel "$system")
    case $system in
        osx-*) set -- "[osx]" --mainExe Roundhouse --icon "$work/Roundhouse.icns" --bundleId dev.tonytins.rhodium.roundhouse \
            --signAppIdentity - --noInst ;; # An ad hoc signature, with no name on it, which an arm64 Mac needs to run anything.
        linux-*) set -- "[linux]" --mainExe Roundhouse --icon "$project/Assets/Roundhouse.png" --categories Development ;;
        win-*) set -- "[win]" --mainExe Roundhouse.exe --icon "$project/Assets/Roundhouse.ico" --shortcuts StartMenuRoot ;;
    esac
    local target=$1; shift
    dotnet vpk "$target" pack "${options[@]}" "$@" >"$log" 2>&1 || { cat "$log" >&2; return 1; }

    # What Velopack makes for updates is left out, since Roundhouse has none.
    local made=$work/packed-$system/Rhodium.Roundhouse-$system name=$out/Roundhouse-$version
    case $system in
        osx-*) mv "$made-Portable.zip" "$name-macos-${system#osx-}.zip" ;;
        linux-*) mv "$work/packed-$system"/*.AppImage "$name-$system.AppImage" ;;
        win-*) mv "$made-Setup.exe" "$name-windows-${system#win-}-setup.exe"; mv "$made-Portable.zip" "$name-windows-${system#win-}.zip" ;;
    esac
}

# These share the project's obj folder, so they go one at a time. Packing doesn't.
for system in "${systems[@]}"; do
    echo "Building for $system"
    dotnet publish "$project" -c Release -r "$system" --self-contained -p:DebugType=none -o "$work/$system" -v quiet -clp:ErrorsOnly
    licences "$work/$system/Licences" "$system"
done

echo "Packing $version"
waiting=()
for system in "${systems[@]}"; do pack "$system" & waiting+=($!); done
failed=false
for one in "${waiting[@]}"; do wait "$one" || failed=true; done
$failed && exit 1
(cd "$out" && ls -1 | grep -F "Roundhouse-$version-" | sed "s|^|dist/roundhouse/|")
