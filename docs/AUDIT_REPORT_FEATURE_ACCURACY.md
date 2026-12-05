# 🎯 Feature Accuracy Audit Report

**Date**: 2026-01-29  
**Scope**: `Core/Services/*.cs` (AntiFake, Hardware, Battery)

## Executive Summary
- **Overall Accuracy**: **High (8/10)**. Logic handles many edge cases (VMs, missing sensors).
- **Robustness**: **Medium (7/10)**. Good fallback mechanisms but relies on some hardcoded paths/values.
- **Future Proofing**: **Low (4/10)**. Validation rules may flag future high-end hardware as "Fake".

## Detailed Findings

### 1. Anti-Spoofing Detection (`AntiFakeService`)
- **Strengths**:
  - Uses a "Trust Level" system (Registry vs SMBIOS).
  - Checks for active spoofing processes (CPU-Z, various BIOS editors).
- **Weaknesses**:
  - **Hardcoded Validation**: `cpu.MaxClockSpeed > 6000` (6GHz) returns false. Recent CPUs (i9-14900KS) hit 6.2GHz. This will flag legitimate top-tier CPUs as fake.
  - **Registry Dependency**: Relies on `HARDWARE\DESCRIPTION\System`. Advanced rootkits can spoof this.

### 2. Hardware Detection (`HardwareService`)
- **Strengths**:
  - **RAM Fallback**: Excellent 3-layer fallback (WMI -> Kernel32 -> ComputerSystem) ensures RAM key presence.
  - **VM Detection**: Robust string matching for major hypervisors.
- **Weaknesses**:
  - **GPU**: Does not distinguish between dGPU vs iGPU clearly (uses list).
  - **Storage**: Basic model/capacity only. No NVMe Health/SMART integration here (handled in separate SmartDataService?).

### 3. Battery Testing (`BatteryTestService`)
- **Strengths**:
  - **Stress Test**: Real-world workload simulation (Browser, Office, CPU Math) is a standout feature.
  - **Chemistry Detection**: Clever string parsing for "LION", "LIPO", "POLYMER".
- **Weaknesses**:
  - **Hardcoded Paths**:
    - Browser paths: `C:\Program Files\Google\Chrome\...`
    - Office paths: `C:\Program Files\Microsoft Office\...`
    - **Impact**: Will fail to detect apps installed in custom locations or per-user (`AppData`).

## Recommendations

### Priority 1: Fix False Positives
1. **Update Validation Logic**: Increase CPU MaxClockSpeed limit to 10GHz to be safe for next 5 years.
   ```csharp
   // Current: > 6000
   // Recommended: > 10000
   ```
2. **Dynamic Paths**: Use Registry to find Browser/Office install locations instead of hardcoded paths.

### Priority 2: enhance Hardware Support
1. **NVMe Support**: Integrate `SmartDataService` into the main `HardwareReport` for SSD health.
2. **GPU Classification**: Tag GPUs as "Integrated" or "Discrete" based on VideoMemory size or name.

### Priority 3: Architecture
1. **Interface Abstraction**: Move WMI calls to `IWmiProvider` to make these services testable (as noted in Test Audit).

## Feature Scorecard

| Feature | Logic | Resilience | Future-Proof | Notes |
|---------|-------|------------|--------------|-------|
| AntiFake | 🟢 Good | 🟡 Med | 🔴 Low | Clock speed limit is too low |
| Hardware Detection | 🟢 Good | 🟢 Good | 🟢 Good | Robust fallbacks |
| Battery Test | 🟢 Excellent | 🟡 Med | 🟡 Med | Hardcoded app paths |
