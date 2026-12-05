#!/bin/bash
# Dựng video hướng dẫn Laptopia từ screenshots + voiceover TTS.
# Mỗi cảnh = 1 segment 1920x1080@30fps H.264 + AAC; cuối cùng concat -c copy.
set -e
DIR="$(cd "$(dirname "$0")" && pwd)"
SH="$DIR/shots"; AU="$DIR/audio"; SEG="$DIR/segments"
mkdir -p "$SEG"
PAD=0.7   # giây lặng thêm vào cuối mỗi cảnh
VOPTS=(-c:v libx264 -preset medium -crf 19 -pix_fmt yuv420p -r 30)
AOPTS=(-c:a aac -b:a 160k -ar 44100 -ac 2)

adur() { ffprobe -v error -show_entries format=duration -of csv=p=0 "$1"; }
ih() { sips -g pixelHeight "$1" | awk '/pixelHeight/{print $2}'; }

# Cảnh tĩnh 1 ảnh: ảnh 3840x2160 (hoặc cao hơn -> crop phần đầu)
static_scene() { # out.mp4 img audio
  local out="$1" img="$2" aud="$3"
  local d total
  d=$(adur "$aud"); total=$(echo "$d + $PAD" | bc)
  ffmpeg -y -loglevel error -loop 1 -framerate 30 -i "$img" -i "$aud" \
    -filter_complex "[0:v]crop=3840:2160:0:0,scale=1920:1080,setsar=1[v];[1:a]apad[a]" \
    -map "[v]" -map "[a]" -t "$total" "${VOPTS[@]}" "${AOPTS[@]}" "$out"
}

# Cảnh cuộn trang dài: crop 2160 chạy từ đỉnh xuống đáy trong toàn bộ thời lượng
scroll_scene() { # out.mp4 img audio
  local out="$1" img="$2" aud="$3"
  local d total h range
  d=$(adur "$aud"); total=$(echo "$d + $PAD" | bc)
  h=$(ih "$img"); range=$((h - 2160))
  ffmpeg -y -loglevel error -loop 1 -framerate 30 -i "$img" -i "$aud" \
    -filter_complex "[0:v]crop=3840:2160:0:'min($range,(t/$total)*$range)',scale=1920:1080,setsar=1[v];[1:a]apad[a]" \
    -map "[v]" -map "[a]" -t "$total" "${VOPTS[@]}" "${AOPTS[@]}" "$out"
}

# Cảnh slideshow N ảnh chia đều thời lượng thoại
slide_scene() { # out.mp4 audio img1 img2 ...
  local out="$1" aud="$2"; shift 2
  local imgs=("$@") n=$# d total per
  d=$(adur "$aud"); total=$(echo "$d + $PAD" | bc)
  per=$(echo "scale=4; $total / $n" | bc)
  local inputs=() fc="" i=0
  for img in "${imgs[@]}"; do
    inputs+=(-loop 1 -framerate 30 -t "$per" -i "$img")
    fc+="[$i:v]crop=3840:2160:0:0,scale=1920:1080,setsar=1[v$i];"
    i=$((i+1))
  done
  local concat_in=""
  for ((j=0; j<n; j++)); do concat_in+="[v$j]"; done
  fc+="${concat_in}concat=n=$n:v=1:a=0[v];[$n:a]apad[a]"
  ffmpeg -y -loglevel error "${inputs[@]}" -i "$aud" \
    -filter_complex "$fc" -map "[v]" -map "[a]" -t "$total" \
    "${VOPTS[@]}" "${AOPTS[@]}" "$out"
}

echo "== Cảnh 1: trang chủ (cuộn)";        scroll_scene "$SEG/01.mp4" "$SH/s01_home.png"     "$AU/s01.m4a"
echo "== Cảnh 2: hub test";                static_scene "$SEG/02.mp4" "$SH/s02_testhub.png"  "$AU/s02.m4a"
echo "== Cảnh 3: kiểm tra nhanh";          static_scene "$SEG/03.mp4" "$SH/s03_quick.png"    "$AU/s03.m4a"
echo "== Cảnh 4: màn hình";                static_scene "$SEG/04.mp4" "$SH/s04_display.png"  "$AU/s04.m4a"
echo "== Cảnh 5: bàn phím + touchpad";     slide_scene  "$SEG/05.mp4" "$AU/s05.m4a" "$SH/s05a_keyboard.png" "$SH/s05b_touchpad.png"
echo "== Cảnh 6: camera + micro";          slide_scene  "$SEG/06.mp4" "$AU/s06.m4a" "$SH/s06a_camera.png" "$SH/s06b_micro.png"
echo "== Cảnh 7: loa + pin + mạng";        slide_scene  "$SEG/07.mp4" "$AU/s07.m4a" "$SH/s07a_speaker.png" "$SH/s07b_battery.png" "$SH/s07c_network.png"
echo "== Cảnh 8: báo cáo";                 static_scene "$SEG/08.mp4" "$SH/s08_report.png"   "$AU/s08.m4a"
echo "== Cảnh 9: công cụ (4 trang)";       slide_scene  "$SEG/09.mp4" "$AU/s09.m4a" "$SH/s09a_advisor.png" "$SH/s09b_game.png" "$SH/s09c_software.png" "$SH/s09d_settings.png"
echo "== Cảnh 10: deals (cuộn)";           scroll_scene "$SEG/10.mp4" "$SH/s10_deals.png"    "$AU/s10.m4a"
echo "== Cảnh 11: kết";                    static_scene "$SEG/11.mp4" "$SH/s11_home2.png"    "$AU/s11.m4a"

echo "== Ghép 11 cảnh"
: > "$SEG/list.txt"
for i in 01 02 03 04 05 06 07 08 09 10 11; do echo "file '$SEG/$i.mp4'" >> "$SEG/list.txt"; done
ffmpeg -y -loglevel error -f concat -safe 0 -i "$SEG/list.txt" -c copy "$DIR/laptopia-huong-dan.mp4"
ffprobe -v error -show_entries format=duration,size -of default=noprint_wrappers=1 "$DIR/laptopia-huong-dan.mp4"
echo "DONE: $DIR/laptopia-huong-dan.mp4"
