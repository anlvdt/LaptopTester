"""Sinh voiceover 11 cảnh bằng OmniVoice (engine từ dtcn-v2, chạy offline)."""
import sys
import logging

logging.basicConfig(level=logging.INFO)
from pathlib import Path

_HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(Path.home() / "Desktop/01_DEV_PROJECTS/MyApps/dtcn-v2/python-sidecar"))

from core.tts.engines.omnivoice import generate_omnivoice_sync  # noqa: E402

AUD = str(_HERE / "audio")
VOICE = "Thúy Vi Podcast (Nữ)"

for n in range(1, 12):
    i = f"{n:02d}"
    with open(f"{AUD}/s{i}.txt", encoding="utf-8") as f:
        text = f.read().strip()
    ok = generate_omnivoice_sync(text, f"{AUD}/s{i}.wav", voice=VOICE)
    print(f"SCENE s{i}: {'OK' if ok else 'FAIL'}", flush=True)

print("ALL DONE", flush=True)
