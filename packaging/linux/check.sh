#!/bin/bash
# 安装后启动，确认窗口出现、能记录输入、Wayland 会话下能授权，最后卸载。需要在 X 会话里运行，只在 CI 上使用。
set -euo pipefail
sudo apt-get install -yq "$(realpath "$1")"
if ldd /usr/lib/keytrace/*.so /usr/lib/keytrace/KeyTrace | grep 'not found'; then exit 1; fi
desktop-file-validate /usr/share/applications/com.linlccc.keytrace.desktop

XDG_DATA_HOME=$(mktemp -d)
export XDG_DATA_HOME
log() { cat artifacts/linux.log "$XDG_DATA_HOME"/KeyTrace/logs/*.log; }
fail() { echo "::error::$1"; log; exit 1; }

echo "== X11 会话：窗口出现并记录输入"
env -u WAYLAND_DISPLAY XDG_SESSION_TYPE=x11 keytrace > artifacts/linux.log 2>&1 &
pid=$!
timeout 30 xdotool search --sync --onlyvisible --name '^KeyTrace ' > /dev/null || fail "没有出现窗口"
sleep 3
xdotool mousemove 400 300 mousemove 500 350 key a key b click 1
sleep 8 # 每 5 秒写入一次
import -window root artifacts/linux.png
kill -0 $pid || fail "程序退出了"
counts=$(python3 - "$XDG_DATA_HOME/KeyTrace/keytrace.db" <<'PYTHON'
import sqlite3, sys
db = sqlite3.connect(sys.argv[1])
print(*(db.execute(f"select count(*) from {t}").fetchone()[0] for t in ("key_events", "mouse_events")))
PYTHON
)
echo "键盘、鼠标记录数：$counts"
read -r keys clicks <<< "$counts"
[ "$keys" -ge 4 ] && [ "$clicks" -ge 2 ] || fail "没有记录到输入"
kill $pid
wait $pid || true

echo "== Wayland 会话：缺少权限时给出提示，授权后设备带上 uaccess 标签"
if grep -qE '^H: Handlers=.*(kbd|mouse)' /proc/bus/input/devices; then
    XDG_SESSION_TYPE=wayland keytrace > artifacts/linux.log 2>&1 &
    pid=$!
    sleep 5
    kill -0 $pid || fail "程序退出了"
    grep -q 'waiting for system permission' "$XDG_DATA_HOME"/KeyTrace/logs/*.log || fail "没有识别出缺少权限"
    kill $pid
    wait $pid || true

    tagged() { udevadm info --export-db | awk -v RS= '/DEVNAME=\/dev\/input\/event/ && /ID_INPUT_(KEY|MOUSE)=1/' | grep -c '^E: CURRENT_TAGS=.*:uaccess:' || true; }
    sudo /usr/lib/keytrace/input-access grant
    [ "$(tagged)" -gt 0 ] || fail "授权没有生效"
else
    echo "::warning::这台机器没有键盘和鼠标设备，跳过"
fi

sudo apt-get remove -yq keytrace
test ! -e /usr/lib/keytrace
test ! -e /etc/udev/rules.d/70-keytrace-input.rules
echo "记录正常，卸载干净"
