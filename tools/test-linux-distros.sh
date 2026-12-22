#!/bin/sh
# Starts the AppImage from release/ in containers of other distributions, under a virtual screen,
# and checks that the window opens and that nothing was written to error.log.
# Needs Docker. Usage: tools/test-linux-distros.sh [image ...]
set -eu

root="$(cd "$(dirname "$0")/.." && pwd)"
image_file="$(ls "$root"/release/TIP-Linux-*-x86_64.AppImage | tail -1)"
[ -f "$image_file" ] || { echo "Build first: tools/build-linux.sh" >&2; exit 1; }

# rockylinux:8 has glibc 2.28, the oldest that TIP supports.
images="${*:-ubuntu:20.04 ubuntu:24.04 debian:12 fedora:latest rockylinux:8 archlinux:latest}"

# A package mirror that does not answer stops the test after 10 minutes instead of holding it.
# Each system installs only a virtual X server and the X libraries that a desktop always has.
cat > "$root/obj/distro-test.sh" <<'EOF'
#!/bin/sh
set -u
if command -v apt-get >/dev/null; then
    export DEBIAN_FRONTEND=noninteractive
    timeout 600 apt-get update -qq >/dev/null && timeout 600 apt-get install -y -qq xvfb x11-utils libfontconfig1 libice6 libsm6 libxcursor1 libxi6 libxrandr2 >/dev/null
    apt-get install -y -qq libssl3 >/dev/null 2>&1 || apt-get install -y -qq libssl1.1 >/dev/null 2>&1
elif command -v dnf >/dev/null; then
    timeout 600 dnf install -y -q xorg-x11-server-Xvfb xwininfo fontconfig libICE libSM libXcursor libXi libXrandr openssl-libs >/dev/null 2>&1 \
        || dnf install -y -q xorg-x11-server-Xvfb xorg-x11-utils fontconfig libICE libSM libXcursor libXi libXrandr openssl-libs >/dev/null
elif command -v zypper >/dev/null; then
    timeout 600 zypper -q -n --gpg-auto-import-keys install xvfb-run xwininfo fontconfig libICE6 libSM6 libXcursor1 libXi6 libXrandr2 >/dev/null
elif command -v pacman >/dev/null; then
    timeout 600 pacman -Sy --noconfirm -q xorg-server-xvfb xorg-xwininfo fontconfig libice libsm libxcursor libxi libxrandr >/dev/null
fi
. /etc/os-release
glibc="$(ldd --version | head -1 | grep -o '[0-9.]*$')"
cp /in/TIP.AppImage /tmp/TIP.AppImage
cd /tmp && ./TIP.AppImage --appimage-extract >/dev/null
missing="$(ldd squashfs-root/usr/lib/tip/*.so squashfs-root/usr/lib/tip/TIP 2>/dev/null | grep 'not found' | sort -u)"
Xvfb :9 -screen 0 1280x800x24 >/dev/null 2>&1 &
sleep 2
DISPLAY=:9 squashfs-root/AppRun --data /tmp/data >/tmp/out.log 2>&1 &
pid=$!
sleep 15
window="$(DISPLAY=:9 xwininfo -root -tree 2>/dev/null | grep -c '"TIP"' || true)"
alive=no; kill -0 $pid 2>/dev/null && alive=yes
DISPLAY=:9 squashfs-root/AppRun --quit; quit=$?
result=FAIL
[ "$alive" = yes ] && [ "$window" -gt 0 ] && [ ! -f /tmp/data/error.log ] && [ -z "$missing" ] && [ $quit -eq 0 ] && result=OK
echo "$result  $PRETTY_NAME  glibc $glibc  running=$alive windows=$window quit=$quit"
[ -n "$missing" ] && echo "  missing: $missing"
[ -f /tmp/data/error.log ] && head -5 /tmp/data/error.log
[ "$result" = OK ] || tail -5 /tmp/out.log
EOF
chmod +x "$root/obj/distro-test.sh"

failed=0
for i in $images; do
    docker run --rm -v "$image_file:/in/TIP.AppImage:ro" -v "$root/obj/distro-test.sh:/in/test.sh:ro" "$i" /in/test.sh || failed=1
done
exit $failed
