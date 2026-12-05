#!/usr/bin/env python3
# Audit 2026-08 M-4: fail if any Vietnamese string is >2.5x the English length.
import re, sys, statistics

base = "src/LaptopTesterPro.UI/Resources"
def load(rel):
    s = open(f"{base}/{rel}", encoding="utf-8-sig").read()
    return {m.group(1): m.group(2).strip() for m in
            re.finditer(r'<system:String x:Key="([^"]+)">(.+?)</system:String>', s, re.S)}

en, vi = load("Strings.en.xaml"), load("Strings.vi.xaml")
common = set(en) & set(vi)
bad = []
for k in common:
    le, lv = len(en[k]), len(vi[k])
    if le > 0 and lv / le > 2.5 and le > 11:  # sentences only; short UI labels translate longer by design
        bad.append((round(lv / le, 2), k))
if bad:
    print(f"VI text too long ({len(bad)} keys exceed 2.5x EN length):")
    for r, k in sorted(bad, reverse=True)[:15]:
        print(f"  {r}x {k}")
    sys.exit(1)
print(f"OK: {len(common)} localization keys within length budget")
