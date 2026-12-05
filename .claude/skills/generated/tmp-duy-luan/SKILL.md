---
name: tmp-duy-luan
description: "Skill for the Tmp_duy_luan area of LaptopTesterPro. 15 symbols across 8 files."
---

# Tmp_duy_luan

15 symbols | 8 files | Cohesion: 98%

## When to Use

- Working with code in `tmp_duy_luan/`
- Understanding how start_test, calculate_elapsed_time, information_process work
- Modifying tmp_duy_luan-related functionality

## Key Files

| File | Symbols |
|------|---------|
| `tmp_duy_luan/utils/__init__.py` | start_file, detect_platform, close_window, custom_scroll |
| `tmp_duy_luan/test.py` | start_test, calculate_elapsed_time, information_process |
| `tmp_duy_luan/main.py` | get_log_path, setup_logging, main |
| `tmp_duy_luan/utils/battery_utils.py` | get_battery_level |
| `tmp_duy_luan/ui/worker.py` | run |
| `tmp_duy_luan/test_cases/youtube_test.py` | run_youtube_test |
| `tmp_duy_luan/test_cases/office_test.py` | run_office_test |
| `tmp_duy_luan/test_cases/browser_test.py` | run_browser_test |

## Entry Points

Start here when exploring this area:

- **`start_test`** (Function) — `tmp_duy_luan/test.py:24`
- **`calculate_elapsed_time`** (Function) — `tmp_duy_luan/test.py:47`
- **`information_process`** (Function) — `tmp_duy_luan/test.py:51`
- **`start_file`** (Function) — `tmp_duy_luan/utils/__init__.py:5`
- **`detect_platform`** (Function) — `tmp_duy_luan/utils/__init__.py:14`

## Key Symbols

| Symbol | Type | File | Line |
|--------|------|------|------|
| `start_test` | Function | `tmp_duy_luan/test.py` | 24 |
| `calculate_elapsed_time` | Function | `tmp_duy_luan/test.py` | 47 |
| `information_process` | Function | `tmp_duy_luan/test.py` | 51 |
| `start_file` | Function | `tmp_duy_luan/utils/__init__.py` | 5 |
| `detect_platform` | Function | `tmp_duy_luan/utils/__init__.py` | 14 |
| `close_window` | Function | `tmp_duy_luan/utils/__init__.py` | 26 |
| `custom_scroll` | Function | `tmp_duy_luan/utils/__init__.py` | 35 |
| `get_battery_level` | Function | `tmp_duy_luan/utils/battery_utils.py` | 5 |
| `run` | Function | `tmp_duy_luan/ui/worker.py` | 26 |
| `run_youtube_test` | Function | `tmp_duy_luan/test_cases/youtube_test.py` | 8 |
| `run_office_test` | Function | `tmp_duy_luan/test_cases/office_test.py` | 16 |
| `run_browser_test` | Function | `tmp_duy_luan/test_cases/browser_test.py` | 8 |
| `get_log_path` | Function | `tmp_duy_luan/main.py` | 16 |
| `setup_logging` | Function | `tmp_duy_luan/main.py` | 38 |
| `main` | Function | `tmp_duy_luan/main.py` | 50 |

## Execution Flows

| Flow | Type | Steps |
|------|------|-------|
| `Run → Detect_platform` | intra_community | 4 |
| `Start_test → Detect_platform` | intra_community | 4 |
| `Run → Get_battery_level` | intra_community | 3 |
| `Run → Start_file` | intra_community | 3 |
| `Start_test → Get_battery_level` | intra_community | 3 |

## How to Explore

1. `gitnexus_context({name: "start_test"})` — see callers and callees
2. `gitnexus_query({query: "tmp_duy_luan"})` — find related execution flows
3. Read key files listed above for implementation details
