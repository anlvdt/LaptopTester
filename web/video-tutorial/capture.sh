#!/bin/bash
CHROME="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
BASE="http://localhost:3001"
OUT="$(cd "$(dirname "$0")" && pwd)/shots"

shoot() {  # name route height
  local name="$1" route="$2" h="${3:-1080}"
  if [ -f "$OUT/$name.png" ]; then echo "SKIP: $name"; return; fi
  local hc=$(curl -s -o /dev/null -w "%{http_code}" "$BASE/vi" --max-time 8)
  if [ "$hc" != "200" ]; then echo "ABORT: server down ($hc) at $name"; exit 1; fi
  local prof="/tmp/lpt-chrome-prof-$name"
  rm -rf "$prof"
  "$CHROME" --headless=new --disable-gpu --hide-scrollbars \
    --user-data-dir="$prof" \
    --use-fake-device-for-media-stream --use-fake-ui-for-media-stream \
    --window-size=1920,"$h" --force-device-scale-factor=2 \
    --virtual-time-budget=9000 \
    --screenshot="$OUT/$name.png" "$BASE$route" > /dev/null 2>&1 &
  local pid=$!
  # đợi tối đa 45s cho file xuất hiện, thêm 2s cho ghi xong, rồi kill
  for _ in $(seq 1 45); do [ -f "$OUT/$name.png" ] && break; sleep 1; done
  sleep 2
  kill -9 "$pid" 2>/dev/null; pkill -9 -f "$prof" 2>/dev/null; wait "$pid" 2>/dev/null
  rm -rf "$prof"
  if [ -f "$OUT/$name.png" ]; then echo "OK: $name"; else echo "FAIL: $name"; fi
}

shoot s01_home        /vi 3200
shoot s02_testhub     /vi/test
shoot s03_quick       /vi/test/quick
shoot s04_display     /vi/test/display
shoot s05a_keyboard   /vi/test/keyboard
shoot s05b_touchpad   /vi/test/touchpad
shoot s06a_camera     /vi/test/camera
shoot s06b_micro      /vi/test/microphone
shoot s07a_speaker    /vi/test/speaker
shoot s07b_battery    /vi/test/battery
shoot s07c_network    /vi/test/network
shoot s08_report      /vi/report
shoot s09a_advisor    /vi/tools/advisor
shoot s09b_game       /vi/tools/game-compat
shoot s09c_software   /vi/tools/software 2000
shoot s09d_settings   /vi/tools/settings
shoot s10_deals       /vi/deals 2200
shoot s11_home2       /vi
