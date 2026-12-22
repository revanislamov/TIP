#!/bin/sh
# Builds release/: TIP for Linux as an AppImage, a tar.gz, a .deb (Debian, Ubuntu, Mint), a .pkg.tar.zst (Arch, CachyOS, Manjaro)
# and SHA256SUMS-Linux.txt.
# Runs on any x86-64 Linux with the .NET 10 SDK, curl and sha256sum. The result needs glibc 2.28 or newer.
set -eu

root="$(cd "$(dirname "$0")/.." && pwd)"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/Directory.Build.props")"
release="$root/release"
work="$root/obj/linux-release"
tools="$root/obj/appimage-tools"

# Fixed versions with fixed hashes, like Nmap in the installer. For a new version change the name and the hash.
TOOL_URL="https://github.com/AppImage/appimagetool/releases/download/1.9.1/appimagetool-x86_64.AppImage"
TOOL_HASH="ed4ce84f0d9caff66f50bcca6ff6f35aae54ce8135408b3fa33abfc3cb384eb0"
RUNTIME_URL="https://github.com/AppImage/type2-runtime/releases/download/20251108/runtime-x86_64"
RUNTIME_HASH="2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d"
NFPM_URL="https://github.com/goreleaser/nfpm/releases/download/v2.49.2/nfpm_2.49.2_Linux_x86_64.tar.gz"
NFPM_HASH="494554fc9105c0bcea5c5e8e6cb9b4ac155ff5b22f27501c9e9e8d8803ca1c15"

fetch() { # url hash file
    if [ -f "$3" ] && echo "$2  $3" | sha256sum -c --status; then return; fi
    curl -fsSL -o "$3.part" "$1"
    echo "$2  $3.part" | sha256sum -c --status || { echo "Wrong hash: $1" >&2; rm -f "$3.part"; exit 1; }
    mv "$3.part" "$3"
}

rm -rf "$work"
mkdir -p "$release" "$work" "$tools"

echo "Publishing TIP $version"
dotnet publish "$root/src/Tip.Desktop.Linux" -c Release -o "$work/TIP" --nologo
# Debugger and tracing files: not needed to run, and the tracing one wants liblttng.
rm -f "$work/TIP/libmscordaccore.so" "$work/TIP/libmscordbi.so" "$work/TIP/libcoreclrtraceptprovider.so" "$work/TIP/createdump" "$work/TIP"/*.pdb
cp "$root/LICENSE" "$root/THIRD_PARTY_NOTICES.md" "$work/TIP/"
cp -r "$root/licenses" "$work/TIP/"

echo "Portable archive"
tar -C "$work" --owner=0 --group=0 -czf "$release/TIP-Linux-$version-x64.tar.gz" TIP

echo "AppImage"
fetch "$TOOL_URL" "$TOOL_HASH" "$tools/appimagetool"
fetch "$RUNTIME_URL" "$RUNTIME_HASH" "$tools/runtime"
chmod +x "$tools/appimagetool"
app="$work/TIP.AppDir"
mkdir -p "$app/usr/lib" "$app/usr/share/applications" "$app/usr/share/icons/hicolor/256x256/apps"
cp -a "$work/TIP" "$app/usr/lib/tip"
cp "$root/installer/linux/AppRun" "$app/AppRun"
chmod +x "$app/AppRun"
cp "$root/installer/linux/tip.desktop" "$app/tip.desktop"
cp "$root/installer/linux/tip.desktop" "$app/usr/share/applications/tip.desktop"
cp "$root/installer/linux/tip.png" "$app/tip.png"
cp "$root/installer/linux/tip.png" "$app/usr/share/icons/hicolor/256x256/apps/tip.png"
ln -s tip.png "$app/.DirIcon"
image="$release/TIP-Linux-$version-x86_64.AppImage"
# Extracted, so that it runs where FUSE is missing, for example in a container.
ARCH=x86_64 "$tools/appimagetool" --appimage-extract-and-run --no-appstream --runtime-file "$tools/runtime" --comp zstd "$app" "$image"
chmod +x "$image"

echo "Packages"
fetch "$NFPM_URL" "$NFPM_HASH" "$tools/nfpm.tar.gz"
tar -C "$tools" -xzf "$tools/nfpm.tar.gz" nfpm
deb="TIP-Linux-$version-amd64.deb"
arch="TIP-Linux-$version-x86_64.pkg.tar.zst"
# nfpm does not expand variables in paths, so the paths are written into a copy of the file.
sed -e "s#\${STAGE}#$work/TIP#g" -e "s#\${VERSION}#$version#g" -e "s#\./tip#$root/installer/linux/tip#g" "$root/installer/linux/nfpm.yaml" > "$work/nfpm.yaml"
"$tools/nfpm" package -f "$work/nfpm.yaml" -p deb -t "$release/$deb"
"$tools/nfpm" package -f "$work/nfpm.yaml" -p archlinux -t "$release/$arch"

cd "$release"
sha256sum "TIP-Linux-$version-x86_64.AppImage" "TIP-Linux-$version-x64.tar.gz" "$deb" "$arch" > SHA256SUMS-Linux.txt
echo "Done:"
ls -la "$release"
