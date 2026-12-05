#!/bin/bash
# Dựng video hướng dẫn Laptopia: ảnh chụp màn hình + voiceover TTS -> MP4 1080p
set -u
WORK="$(cd "$(dirname "$0")" && pwd)"
SHOTS="$WORK/shots"
AUD="$WORK/audio"
SEG="$WORK/segments"
FONT="/System/Library/Fonts/Supplemental/Arial Unicode.ttf"
mkdir -p "$SEG"

adur() { ffprobe -v error -show_entries format=duration -of csv=p=0 "$1"; }

label_filter() { # $1 = text
  printf "drawtext=fontfile='%s':text='%s':fontsize=42:fontcolor=white:box=1:boxcolor=black@0.55:boxborderw=20:x=60:y=h-th-60" "$FONT" "$1"
}

# Cảnh cuộn trang (ảnh cao): cuộn từ đỉnh xuống đáy, dừng 1.2s ở hai đầu
scroll_scene() { # $1=id $2=image $3=label
  local id="$1" img="$2" lbl="$3"
  local d; d=$(adur "$AUD/$id.m4a")
  local D; D=$(python3 -c "print(round($d + 0.5, 2))")
  local lf; lf=$(label_filter "$lbl")
  ffmpeg -y -loglevel error \
    -loop 1 -framerate 30 -i "$SHOTS/$img" -i "$AUD/$id.m4a" \
    -t "$D" \
    -filter_complex "[0:v]crop=w=iw:h=2160:x=0:y='clip((ih-2160)*(t-1.2)/($D-2.4),0,ih-2160)',scale=1920:1080,$lf,format=yuv420p[v];[1:a]apad[a]" \
    -map "[v]" -map "[a]" -t "$D" \
    -c:v libx264 -preset medium -crf 19 -r 30 \
    -c:a aac -b:a 160k -ar 44100 -ac 2 \
    "$SEG/$id.mp4" && echo "seg OK: $id (${D}s)"
}

# Cảnh tĩnh: 1..N ảnh chia đều thời lượng audio
static_scene() { # $1=id $2=label $3..=images
  local id="$1" lbl="$2"; shift 2
  local imgs=("$@")
  local n=${#imgs[@]}
  local d; d=$(adur "$AUD/$id.m4a")
  local D; D=$(python3 -c "print(round($d + 0.5, 2))")
  local per; per=$(python3 -c "print(round($D/$n, 3))")
  local list="$SEG/$id.txt"
  : > "$list"
  for img in "${imgs[@]}"; do
    echo "file '$SHOTS/$img'" >> "$list"
    echo "duration $per" >> "$list"
  done
  echo "file '$SHOTS/${imgs[$((n-1))]}'" >> "$list"
  local lf; lf=$(label_filter "$lbl")
  ffmpeg -y -loglevel error \
    -f concat -safe 0 -i "$list" -i "$AUD/$id.m4a" \
    -filter_complex "[0:v]scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:(oh-ih)/2,fps=30,$lf,format=yuv420p[v];[1:a]apad[a]" \
    -map "[v]" -map "[a]" -t "$D" \
    -c:v libx264 -preset medium -crf 19 -r 30 \
    -c:a aac -b:a 160k -ar 44100 -ac 2 \
    "$SEG/$id.mp4" && echo "seg OK: $id (${D}s)"
}

scroll_scene s01 s01_home.png "Laptopia — kiểm tra laptop ngay trên trình duyệt"
static_scene s02 "Hai chế độ kiểm tra"            s02_testhub.png
static_scene s03 "Kiểm tra nhanh"                  s03_quick.png
static_scene s04 "Kiểm tra màn hình"               s04_display.png
static_scene s05 "Bàn phím và touchpad"            s05a_keyboard.png s05b_touchpad.png
static_scene s06 "Camera và micro"                 s06a_camera.png s06b_micro.png
static_scene s07 "Loa, pin và mạng"                s07a_speaker.png s07b_battery.png s07c_network.png
static_scene s08 "Kết quả và báo cáo"              s08_report.png
static_scene s09 "Công cụ bổ trợ"                  s09a_advisor.png s09b_game.png s09c_software.png s09d_settings.png
scroll_scene s10 s10_deals.png "Deal hời — minh bạch affiliate"
static_scene s11 "Miễn phí — chạy ngay trên trình duyệt" s11_home2.png

# Ghép 11 phân cảnh
CONCAT="$SEG/all.txt"
: > "$CONCAT"
for i in 01 02 03 04 05 06 07 08 09 10 11; do
  echo "file '$SEG/s$i.mp4'" >> "$CONCAT"
done
ffmpeg -y -loglevel error -f concat -safe 0 -i "$CONCAT" -c copy "$WORK/laptopia-huong-dan-su-dung.mp4" \
  && echo "FINAL OK: $WORK/laptopia-huong-dan-su-dung.mp4" \
  && ffprobe -v error -show_entries format=duration,size -of default=noprint_wrappers=1 "$WORK/laptopia-huong-dan-su-dung.mp4"
