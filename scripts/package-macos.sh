#!/usr/bin/env bash
set -euo pipefail

if [ "$#" -lt 3 ]; then
  echo "usage: $0 <version> <rid> <publish-dir> [archive]" >&2
  exit 1
fi

version="$1"
rid="$2"
publish_dir="$3"
archive="${4:-artifacts/KeyTrace-$version-$rid.tar.gz}"

case "$rid" in
  osx-*) ;;
  *)
    echo "macOS bundle requires an osx-* RID, got: $rid" >&2
    exit 1
    ;;
esac

if [ ! -f "$publish_dir/KeyTrace" ]; then
  echo "Published KeyTrace executable not found in $publish_dir" >&2
  exit 1
fi
if [ -e "$publish_dir/KeyTrace.dll" ]; then
  echo "Expected a NativeAOT publish, but KeyTrace.dll is present in $publish_dir" >&2
  exit 1
fi

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
work_dir="$(mktemp -d "${TMPDIR:-/tmp}/keytrace-app.XXXXXX")"
trap 'rm -rf "$work_dir"' EXIT

app="$work_dir/KeyTrace.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp -R "$publish_dir"/. "$app/Contents/MacOS"/
find "$app/Contents/MacOS" \( -name '*.pdb' -o -name '*.dbg' \) -type f -delete
find "$app/Contents/MacOS" -name '*.dSYM' -type d -prune -exec rm -rf {} +
if [ -d "$app/Contents/MacOS/LICENSES" ]; then
  mv "$app/Contents/MacOS/LICENSES" "$app/Contents/Resources/LICENSES"
fi
cp "$repo_root/src/KeyTrace/Assets/Icons/keytrace.icns" "$app/Contents/Resources/KeyTrace.icns"
chmod +x "$app/Contents/MacOS/KeyTrace"

build_version="${KEYTRACE_BUILD_VERSION:-$(date -u +%Y%m%d%H%M)}"
cat > "$app/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
	<key>CFBundleDevelopmentRegion</key>
	<string>zh_CN</string>
	<key>CFBundleDisplayName</key>
	<string>KeyTrace</string>
	<key>CFBundleExecutable</key>
	<string>KeyTrace</string>
	<key>CFBundleIconFile</key>
	<string>KeyTrace.icns</string>
	<key>CFBundleIdentifier</key>
	<string>com.linlccc.keytrace</string>
	<key>CFBundleInfoDictionaryVersion</key>
	<string>6.0</string>
	<key>CFBundleName</key>
	<string>KeyTrace</string>
	<key>CFBundlePackageType</key>
	<string>APPL</string>
	<key>CFBundleShortVersionString</key>
	<string>${version}</string>
	<key>CFBundleVersion</key>
	<string>${build_version}</string>
	<key>LSApplicationCategoryType</key>
	<string>public.app-category.utilities</string>
	<key>LSMinimumSystemVersion</key>
	<string>12.0</string>
	<key>NSHighResolutionCapable</key>
	<true/>
	<key>NSPrincipalClass</key>
	<string>NSApplication</string>
</dict>
</plist>
EOF

plutil -lint "$app/Contents/Info.plist" >/dev/null

for dylib in "$app/Contents/MacOS/"*.dylib; do
  if [ -f "$dylib" ]; then
    codesign --force --sign - "$dylib"
  fi
done
codesign --force --sign - "$app"
codesign --verify --deep --strict --verbose=2 "$app"

mkdir -p "$(dirname "$archive")"
archive="$(cd "$(dirname "$archive")" && pwd)/$(basename "$archive")"
COPYFILE_DISABLE=1 tar -czf "$archive" -C "$work_dir" "KeyTrace.app"
echo "Packaged $archive"
