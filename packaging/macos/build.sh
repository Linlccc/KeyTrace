#!/bin/bash
# 生成 macOS 安装包：packaging/macos/build.sh [arm64|x64]
set -euo pipefail
cd "$(dirname "$0")/../.."
arch=${1:-arm64}
version=$(dotnet msbuild src/KeyTrace -getProperty:Version)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

dotnet publish src/KeyTrace -c Release -r "osx-$arch" -o "$work/publish"

app="$work/dmg/KeyTrace.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources" artifacts
cp "$work/publish/KeyTrace" "$work/publish/"*.dylib "$app/Contents/MacOS/"
cp src/KeyTrace/Assets/Icons/keytrace.icns "$app/Contents/Resources/KeyTrace.icns"
cp -R LICENSE "$work/publish/LICENSES" "$app/Contents/Resources/"
# 2.0.0 用构建时间作内部版本号，沿用同一规则才能保证新版本更大
sed "s/@VERSION@/$version/; s/@BUILD@/$(date -u +%Y%m%d%H%M)/" packaging/macos/Info.plist > "$app/Contents/Info.plist"

# 没有苹果开发者证书，只做本地签名（Apple 芯片上没有签名的程序不能运行）
codesign --force --sign - "$app/Contents/MacOS/"*.dylib
codesign --force --sign - "$app"
codesign --verify --deep --strict "$app"

ln -s /Applications "$work/dmg/Applications"
dmg="artifacts/KeyTrace-$version-macos-$arch.dmg"
# hdiutil 自己估算的大小有时不够，会报“No space left on device”。多留的空白压缩后不占地方
size=$(($(du -sm "$work/dmg" | cut -f1) + 100))
hdiutil create -ov -volname KeyTrace -srcfolder "$work/dmg" -size "${size}m" -format UDZO "$dmg"
echo "$dmg"
