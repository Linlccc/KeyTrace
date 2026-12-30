#!/bin/bash
# 从安装包装到临时目录并启动，看到窗口才算通过。只在 CI 上运行。
set -euo pipefail
cd "$(dirname "$0")/../.."
work=$(mktemp -d)
hdiutil attach -quiet -nobrowse -readonly -mountpoint "$work/disk" "$1"
cp -R "$work/disk/KeyTrace.app" "$work/"
hdiutil detach -quiet "$work/disk"
codesign --verify --deep --strict "$work/KeyTrace.app"

open "$work/KeyTrace.app"
cat > "$work/window.swift" <<'SWIFT'
import CoreGraphics
let windows = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as! [[String: Any]]
let found = windows.contains { w in
    w["kCGWindowOwnerName"] as? String == "KeyTrace" && ((w["kCGWindowBounds"] as? [String: Double])?["Width"] ?? 0) > 500
}
print(found ? "yes" : "no")
SWIFT
swiftc -o "$work/window" "$work/window.swift"
for _ in $(seq 30); do
    [ "$("$work/window")" = yes ] && break
    sleep 1
done
sleep 2
screencapture -x artifacts/macos.png || true
if [ "$("$work/window")" != yes ]; then
    echo "::error::没有出现窗口"
    cat ~/Library/Application\ Support/KeyTrace/logs/*.log ~/Library/Logs/DiagnosticReports/KeyTrace*.ips 2>/dev/null | head -200
    exit 1
fi
pkill -f "$work/KeyTrace.app"
echo "窗口正常出现"
