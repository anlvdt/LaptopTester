---
name: ui
description: "Skill for the Ui area of LaptopTesterPro. 24 symbols across 3 files."
---

# Ui

24 symbols | 3 files | Cohesion: 88%

## When to Use

- Working with code in `tmp_duy_luan/`
- Understanding how pause, resume, stop work
- Modifying ui-related functionality

## Key Files

| File | Symbols |
|------|---------|
| `tmp_duy_luan/ui/main_window.py` | _test_office, _browse_log_location, _is_worker_running, _on_start, _on_pause (+14) |
| `tmp_duy_luan/ui/worker.py` | pause, resume, stop |
| `tmp_duy_luan/ui/checklist_dialog.py` | __init__, _setup_ui |

## Entry Points

Start here when exploring this area:

- **`pause`** (Function) — `tmp_duy_luan/ui/worker.py:98`
- **`resume`** (Function) — `tmp_duy_luan/ui/worker.py:102`
- **`stop`** (Function) — `tmp_duy_luan/ui/worker.py:106`
- **`closeEvent`** (Function) — `tmp_duy_luan/ui/main_window.py:473`

## Key Symbols

| Symbol | Type | File | Line |
|--------|------|------|------|
| `pause` | Function | `tmp_duy_luan/ui/worker.py` | 98 |
| `resume` | Function | `tmp_duy_luan/ui/worker.py` | 102 |
| `stop` | Function | `tmp_duy_luan/ui/worker.py` | 106 |
| `closeEvent` | Function | `tmp_duy_luan/ui/main_window.py` | 473 |
| `_test_office` | Function | `tmp_duy_luan/ui/main_window.py` | 270 |
| `_browse_log_location` | Function | `tmp_duy_luan/ui/main_window.py` | 280 |
| `_is_worker_running` | Function | `tmp_duy_luan/ui/main_window.py` | 293 |
| `_on_start` | Function | `tmp_duy_luan/ui/main_window.py` | 297 |
| `_on_pause` | Function | `tmp_duy_luan/ui/main_window.py` | 343 |
| `_resume_test` | Function | `tmp_duy_luan/ui/main_window.py` | 358 |
| `_on_stop` | Function | `tmp_duy_luan/ui/main_window.py` | 368 |
| `_set_status` | Function | `tmp_duy_luan/ui/main_window.py` | 447 |
| `_append_log` | Function | `tmp_duy_luan/ui/main_window.py` | 452 |
| `__init__` | Function | `tmp_duy_luan/ui/main_window.py` | 24 |
| `_setup_ui` | Function | `tmp_duy_luan/ui/main_window.py` | 74 |
| `_setup_timer` | Function | `tmp_duy_luan/ui/main_window.py` | 236 |
| `_setup_logging` | Function | `tmp_duy_luan/ui/main_window.py` | 247 |
| `_apply_styles` | Function | `tmp_duy_luan/ui/main_window.py` | 261 |
| `_update_battery` | Function | `tmp_duy_luan/ui/main_window.py` | 425 |
| `_cleanup_test` | Function | `tmp_duy_luan/ui/main_window.py` | 380 |

## Connected Areas

| Area | Connections |
|------|-------------|
| Tmp_duy_luan | 1 calls |

## How to Explore

1. `gitnexus_context({name: "pause"})` — see callers and callees
2. `gitnexus_query({query: "ui"})` — find related execution flows
3. Read key files listed above for implementation details
