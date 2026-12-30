#!/bin/bash
# 生成 Debian / Ubuntu 安装包：packaging/linux/build.sh [x64|arm64]
# 需要 clang 和 zlib1g-dev。编译出的程序不能在 glibc 更旧的系统上运行，所以要在支持的最旧系统（Ubuntu 22.04）上打包
set -euo pipefail
cd "$(dirname "$0")/../.."
arch=${1:-x64}
case $arch in x64) deb_arch=amd64 ;; arm64) deb_arch=arm64 ;; *) echo "不支持 $arch" >&2; exit 1 ;; esac
version=$(dotnet msbuild src/KeyTrace -getProperty:Version)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

dotnet publish src/KeyTrace -c Release -r "linux-$arch" -o "$work/publish"

root="$work/root"
lib="$root/usr/lib/keytrace"
install -Dm755 "$work/publish/KeyTrace" "$lib/KeyTrace"
install -m644 "$work/publish/"*.so "$lib/"
install -m755 packaging/linux/input-access "$lib/"
install -m644 packaging/linux/70-keytrace-input.rules "$lib/"
install -d "$root/usr/bin" "$root/usr/share/doc/keytrace" "$root/DEBIAN" artifacts
ln -s ../lib/keytrace/KeyTrace "$root/usr/bin/keytrace"
install -Dm644 packaging/linux/com.linlccc.keytrace.policy "$root/usr/share/polkit-1/actions/com.linlccc.keytrace.policy"
install -Dm644 packaging/linux/com.linlccc.keytrace.desktop "$root/usr/share/applications/com.linlccc.keytrace.desktop"
install -Dm644 packaging/linux/icon.png "$root/usr/share/icons/hicolor/512x512/apps/keytrace.png"
install -m644 LICENSE "$root/usr/share/doc/keytrace/copyright"
cp -r "$work/publish/LICENSES" "$root/usr/share/doc/keytrace/"
chmod -R u=rwX,go=rX "$root/usr/share/doc"
install -m755 packaging/linux/prerm "$root/DEBIAN/prerm"

# 名称里带 t64 的是 Ubuntu 24.04 / Debian 13 起的新包名；libicu 每个发行版的版本不同
# libinput / libwayland 用于 Wayland 会话的监听，libxtst / libxt 用于 X11 会话
cat > "$root/DEBIAN/control" <<CONTROL
Package: keytrace
Version: $version
Architecture: $deb_arch
Maintainer: KeyTrace <noreply@github.com>
Homepage: https://github.com/Linlccc/KeyTrace
Section: utils
Priority: optional
Installed-Size: $(du -sk "$root/usr" | cut -f1)
Depends: libc6 (>= $(ldd --version | sed -n '1s/.* //p')), libgcc-s1, libstdc++6, libssl3t64 | libssl3, libicu78 | libicu77 | libicu76 | libicu75 | libicu74 | libicu72 | libicu70, libglib2.0-0t64 | libglib2.0-0, libfontconfig1, libx11-6, libxext6, libxi6, libxrandr2, libxtst6, libxt6t64 | libxt6, libinput10, libudev1, libwayland-client0, libwayland-egl1, libxkbcommon0, libegl1, libgles2
Recommends: pkexec | policykit-1, acl, fonts-noto-cjk
Description: Keyboard and mouse usage statistics
 像素 RPG 风的键盘 / 鼠标使用统计工具，数据只保存在本机。
CONTROL
deb="artifacts/KeyTrace-$version-linux-$arch.deb"
dpkg-deb --root-owner-group --build "$root" "$deb"
