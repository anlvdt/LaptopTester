namespace LaptopTesterPro.Core.Services;

public partial class ExpertAdvisorService
{
    #region GPU Analysis
    public GpuAssessment AnalyzeGpu(string gpuName, long vramBytes, string driverVersion)
    {
        var vramGB = vramBytes / (1024.0 * 1024 * 1024);
        var tier = DetermineGpuTier(gpuName, vramGB);
        var isIntegrated = IsIntegratedGpu(gpuName);
        var useCases = GetGpuUseCases(tier, isIntegrated);
        var warnings = GetGpuWarnings(gpuName, vramGB, driverVersion, isIntegrated);
        var recommendation = GetGpuRecommendation(tier, isIntegrated);

        return new GpuAssessment(
            GpuName: gpuName,
            VramGB: vramGB,
            DriverVersion: driverVersion,
            Tier: tier,
            UseCases: useCases,
            Warnings: warnings,
            Recommendation: recommendation,
            IsGoodForGaming: tier >= GpuTier.MidRange,
            IsGoodForCreative: tier >= GpuTier.MidRange || (isIntegrated && gpuName.ToLower().Contains("iris")),
            IsIntegrated: isIntegrated
        );
    }

    private bool IsIntegratedGpu(string gpuName)
    {
        var name = gpuName.ToLower();
        
        // Intel Arc discrete GPUs (A770, A750, A580, A380, A370M) are NOT integrated
        if (name.Contains("arc a") || name.Contains("arc b"))
            return false;
        
        // Apple GPUs are technically integrated but are high-performance
        if (name.Contains("apple") && (name.Contains("gpu") || name.Contains("m1") || name.Contains("m2") || name.Contains("m3") || name.Contains("m4")))
            return true;
        
        // Intel integrated: UHD, HD, Iris, Arc Graphics (Meteor Lake integrated != Arc A-series discrete)
        if (name.Contains("uhd") || name.Contains("iris") || name.Contains("intel hd") ||
            (name.Contains("intel") && name.Contains("graphics") && !name.Contains("arc a")))
            return true;
        
        // AMD integrated: Vega, Radeon Graphics (generic), Radeon xxxM (660M, 680M, 780M, 890M)
        if (name.Contains("vega") || name.Contains("radeon graphics") || name.Contains("adreno") || name.Contains("mali"))
            return true;
        
        // AMD Radeon M-series integrated (e.g., "Radeon 780M", "Radeon 680M") 
        if (name.Contains("radeon") && System.Text.RegularExpressions.Regex.IsMatch(name, @"radeon\s+\d{3}m"))
            return true;
        
        return false;
    }

    private GpuTier DetermineGpuTier(string gpuName, double vramGB)
    {
        var name = gpuName.ToLower();
        
        // NVIDIA RTX 50 Series (2025+) - Desktop vs Laptop differentiation
        if (name.Contains("rtx 5090") && !name.Contains("laptop")) return GpuTier.Flagship;
        if (name.Contains("rtx 5090") && name.Contains("laptop")) return GpuTier.HighEnd; // Laptop variant ~70% desktop
        if (name.Contains("rtx 5080")) return GpuTier.Flagship;
        if (name.Contains("rtx 5070")) return GpuTier.HighEnd;
        if (name.Contains("rtx 5060") || name.Contains("rtx 5050")) return GpuTier.MidRange;
        
        // NVIDIA RTX 40 Series - Laptop GPUs
        if (name.Contains("rtx 4090") && !name.Contains("laptop")) return GpuTier.Flagship;
        if (name.Contains("rtx 4090") && name.Contains("laptop")) return GpuTier.HighEnd;
        if (name.Contains("rtx 4080")) return GpuTier.Flagship;
        if (name.Contains("rtx 4070")) return GpuTier.HighEnd;
        if (name.Contains("rtx 4060")) return GpuTier.HighEnd; // Good for 1440p
        if (name.Contains("rtx 4050")) return GpuTier.MidRange;
        
        // NVIDIA RTX 30 Series (still common in 2026)
        if (name.Contains("rtx 3090") || name.Contains("rtx 3080")) return GpuTier.HighEnd;
        if (name.Contains("rtx 3070")) return GpuTier.HighEnd;
        if (name.Contains("rtx 3060")) return GpuTier.MidRange;
        if (name.Contains("rtx 3050")) return GpuTier.MidRange;
        
        // NVIDIA RTX 20 Series - considered older now
        if (name.Contains("rtx 2080") || name.Contains("rtx 2070")) return GpuTier.MidRange;
        if (name.Contains("rtx 2060") || name.Contains("rtx 2050")) return GpuTier.Budget;
        
        // NVIDIA GTX Series - budget category in 2026
        if (name.Contains("gtx 1660") || name.Contains("gtx 1650")) return GpuTier.Budget;
        if (name.Contains("gtx 1050") || name.Contains("gtx 1060")) return GpuTier.Budget;
        if (name.Contains("gtx")) return GpuTier.Budget;
        
        // AMD RX 8000 Series (2025+) - RDNA 4
        if (name.Contains("rx 8900")) return GpuTier.Flagship;
        if (name.Contains("rx 8800")) return GpuTier.Flagship;
        if (name.Contains("rx 8700") || name.Contains("rx 8600")) return GpuTier.HighEnd;
        if (name.Contains("rx 8500") || name.Contains("rx 8400")) return GpuTier.MidRange;
        
        // AMD RX 7000 Series - RDNA 3
        if (name.Contains("rx 7900")) return GpuTier.Flagship;
        if (name.Contains("rx 7800") || name.Contains("rx 7700")) return GpuTier.HighEnd;
        if (name.Contains("rx 7600")) return GpuTier.MidRange;
        
        // AMD RX 6000 Series
        if (name.Contains("rx 6900") || name.Contains("rx 6800")) return GpuTier.HighEnd;
        if (name.Contains("rx 6700") || name.Contains("rx 6600")) return GpuTier.MidRange;
        if (name.Contains("rx 6500") || name.Contains("rx 6400")) return GpuTier.Budget;
        
        // Intel Arc Discrete GPUs
        if (name.Contains("arc a770") || name.Contains("arc a750")) return GpuTier.MidRange;
        if (name.Contains("arc a580") || name.Contains("arc a380")) return GpuTier.Budget;
        if (name.Contains("arc a370m") || name.Contains("arc a350m")) return GpuTier.Budget;
        
        // ========== INTEGRATED GPUs (2024-2026) ==========
        
        // Intel Arc Graphics (Meteor Lake, Lunar Lake) - best integrated
        if (name.Contains("arc graphics") || name.Contains("arc 140v") || name.Contains("arc 130v"))
            return GpuTier.Integrated; // But better than older integrated
        
        // Intel Iris Xe (Tiger Lake, Alder Lake)
        if (name.Contains("iris xe") || name.Contains("iris plus")) return GpuTier.Integrated;
        
        // Intel UHD Graphics
        if (name.Contains("uhd 7") || name.Contains("uhd 6")) return GpuTier.Integrated;
        if (name.Contains("uhd") || name.Contains("intel hd")) return GpuTier.Integrated;
        
        // AMD Radeon 8xxM (Strix Point - 2024+) - best RDNA 3.5 integrated
        if (name.Contains("radeon 890m") || name.Contains("radeon 880m")) return GpuTier.Integrated;
        
        // AMD Radeon 7xxM (Phoenix, Hawk Point)
        if (name.Contains("radeon 780m") || name.Contains("radeon 760m") || name.Contains("radeon 740m"))
            return GpuTier.Integrated;
        
        // AMD Radeon Vega (older)
        if (name.Contains("vega") || name.Contains("radeon graphics")) return GpuTier.Integrated;
        
        // Qualcomm Adreno (Snapdragon X)
        if (name.Contains("adreno") || name.Contains("adreno x1")) return GpuTier.Integrated;
        
        // Apple GPU (reference)
        if (name.Contains("apple") && (name.Contains("gpu") || name.Contains("m1") || name.Contains("m2") || name.Contains("m3") || name.Contains("m4")))
            return GpuTier.Integrated;
        
        // Mali (embedded/mobile)
        if (name.Contains("mali")) return GpuTier.Integrated;
        
        // Fallback by VRAM (2026 standards)
        if (vramGB >= 16) return GpuTier.Flagship;   // RTX 4090/5090
        if (vramGB >= 12) return GpuTier.HighEnd;    // RTX 4080/4070
        if (vramGB >= 8) return GpuTier.HighEnd;     // RTX 4060/3070
        if (vramGB >= 6) return GpuTier.MidRange;    // RTX 3060/4050
        if (vramGB >= 4) return GpuTier.Budget;      // Minimum for modern games
        return GpuTier.Integrated;
    }

    private List<string> GetGpuUseCases(GpuTier tier, bool isIntegrated)
    {
        if (isIntegrated)
        {
            return new List<string>
            {
                _l.Get("advisor.gpu.usecase.office"),
                _l.Get("advisor.gpu.usecase.browse"),
                _l.Get("advisor.gpu.usecase.video1080p"),
                _l.Get("advisor.gpu.usecase.lightgaming")
            };
        }

        return tier switch
        {
            GpuTier.Flagship => new List<string>
            {
                _l.Get("advisor.gpu.usecase.gaming4k"),
                _l.Get("advisor.gpu.usecase.render8k"),
                _l.Get("advisor.gpu.usecase.aiml"),
                _l.Get("advisor.gpu.usecase.vr")
            },
            GpuTier.HighEnd => new List<string>
            {
                _l.Get("advisor.gpu.usecase.gaming1440p"),
                _l.Get("advisor.gpu.usecase.edit4k"),
                _l.Get("advisor.gpu.usecase.design3d"),
                _l.Get("advisor.gpu.usecase.streaming")
            },
            GpuTier.MidRange => new List<string>
            {
                _l.Get("advisor.gpu.usecase.gaming1080p"),
                _l.Get("advisor.gpu.usecase.editbasic"),
                _l.Get("advisor.gpu.usecase.esports")
            },
            GpuTier.Budget => new List<string>
            {
                _l.Get("advisor.gpu.usecase.esportslow"),
                _l.Get("advisor.gpu.usecase.oldgames"),
                _l.Get("advisor.gpu.usecase.photoedit")
            },
            _ => new List<string>
            {
                _l.Get("advisor.gpu.usecase.basicoffice"),
                _l.Get("advisor.gpu.usecase.video")
            }
        };
    }

    private List<string> GetGpuWarnings(string gpuName, double vramGB, string driverVersion, bool isIntegrated)
    {
        var warnings = new List<string>();
        var name = gpuName.ToLower();
        
        if (isIntegrated) warnings.Add(_l.Get("advisor.gpu.warn.integrated"));
        if (vramGB < 4 && !isIntegrated) warnings.Add(_l.Get("advisor.gpu.warn.lowvram"));
        if (name.Contains("gtx 9") || name.Contains("gtx 10") || name.Contains("rx 5")) 
            warnings.Add(_l.Get("advisor.gpu.warn.oldgen"));
        
        return warnings;
    }

    private string GetGpuRecommendation(GpuTier tier, bool isIntegrated)
    {
        if (tier >= GpuTier.HighEnd) return _l.Get("advisor.gpu.rec.excellent");
        if (tier == GpuTier.MidRange) return _l.Get("advisor.gpu.rec.good");
        if (tier == GpuTier.Budget) return _l.Get("advisor.gpu.rec.basic");
        if (isIntegrated) return _l.Get("advisor.gpu.rec.integrated");
        return _l.Get("advisor.gpu.rec.limited");
    }
    #endregion

    #region Battery Analysis
    public BatteryAssessment AnalyzeBattery(int designCapacityMWh, int fullChargeCapacityMWh, int cycleCount, string chemistry)
    {
        var designWh = designCapacityMWh / 1000.0;
        var currentWh = fullChargeCapacityMWh / 1000.0;
        var isUnavailable = designCapacityMWh <= 0 || fullChargeCapacityMWh < 0;
        var healthPercent = isUnavailable ? 0 : (fullChargeCapacityMWh * 100.0 / designCapacityMWh);

        if (isUnavailable)
        {
            return new BatteryAssessment(
                DesignCapacityWh: designWh,
                CurrentCapacityWh: currentWh,
                HealthPercent: 0,
                CycleCount: cycleCount,
                Chemistry: chemistry,
                Tier: BatteryTier.Fair,
                UseCases: GetBatteryUseCases(BatteryTier.Fair, currentWh),
                Warnings: new List<string> { _l.Get("battery.healthUnavailable") },
                Recommendation: _l.Get("battery.healthUnavailable"),
                EstimatedLifespan: _l.Get("battery.healthUnavailable"),
                ShouldReplace: false
            );
        }

        var tier = DetermineBatteryTier(healthPercent, cycleCount);
        var useCases = GetBatteryUseCases(tier, currentWh);
        var warnings = GetBatteryWarnings(healthPercent, cycleCount);
        var recommendation = GetBatteryRecommendation(tier, healthPercent, cycleCount);
        var lifespan = EstimateBatteryLifespan(healthPercent, cycleCount);

        return new BatteryAssessment(
            DesignCapacityWh: designWh,
            CurrentCapacityWh: currentWh,
            HealthPercent: healthPercent,
            CycleCount: cycleCount,
            Chemistry: chemistry,
            Tier: tier,
            UseCases: useCases,
            Warnings: warnings,
            Recommendation: recommendation,
            EstimatedLifespan: lifespan,
            ShouldReplace: healthPercent < 50 || cycleCount > 800
        );
    }

    private BatteryTier DetermineBatteryTier(double healthPercent, int cycleCount)
    {
        if (healthPercent >= 90 && cycleCount < 100) return BatteryTier.Excellent;
        if (healthPercent >= 80 && cycleCount < 300) return BatteryTier.Good;
        if (healthPercent >= 60 && cycleCount < 500) return BatteryTier.Fair;
        if (healthPercent >= 40) return BatteryTier.Poor;
        return BatteryTier.Critical;
    }

    private List<string> GetBatteryUseCases(BatteryTier tier, double currentWh)
    {
        return tier switch
        {
            BatteryTier.Excellent => new List<string>
            {
                _l.Get("advisor.battery.usecase.allday"),
                _l.Get("advisor.battery.usecase.travel"),
                _l.Get("advisor.battery.usecase.outdoor"),
                _l.Get("advisor.battery.usecase.meeting")
            },
            BatteryTier.Good => new List<string>
            {
                _l.Get("advisor.battery.usecase.halfday"),
                _l.Get("advisor.battery.usecase.shorttrip"),
                _l.Get("advisor.battery.usecase.cafe")
            },
            BatteryTier.Fair => new List<string>
            {
                _l.Get("advisor.battery.usecase.fewhours"),
                _l.Get("advisor.battery.usecase.nearpower")
            },
            _ => new List<string>
            {
                _l.Get("advisor.battery.usecase.pluggedin"),
                _l.Get("advisor.battery.usecase.desktop")
            }
        };
    }

    private List<string> GetBatteryWarnings(double healthPercent, int cycleCount)
    {
        var warnings = new List<string>();
        
        if (healthPercent < 40) warnings.Add(_l.Get("advisor.battery.criticalHealth"));
        else if (healthPercent < 60) warnings.Add(_l.Get("advisor.battery.lowHealth"));
        else if (healthPercent < 80) warnings.Add(_l.Get("advisor.battery.degrading"));
        
        if (cycleCount > 800) warnings.Add(_l.Get("advisor.battery.highCycles"));
        else if (cycleCount > 500) warnings.Add(_l.Get("advisor.battery.manyCycles"));
        
        return warnings;
    }

    private string GetBatteryRecommendation(BatteryTier tier, double healthPercent, int cycleCount)
    {
        return tier switch
        {
            BatteryTier.Excellent => _l.Get("advisor.battery.excellent"),
            BatteryTier.Good => _l.Get("advisor.battery.good"),
            BatteryTier.Fair => _l.Get("advisor.battery.fair"),
            BatteryTier.Poor => _l.Get("advisor.battery.poor"),
            _ => _l.Get("advisor.battery.critical")
        };
    }

    private string EstimateBatteryLifespan(double healthPercent, int cycleCount)
    {
        if (healthPercent >= 90 && cycleCount < 100) return _l.Get("advisor.batteryNew");
        if (healthPercent >= 80 && cycleCount < 300) return _l.Get("advisor.batteryGood");
        if (healthPercent >= 60) return _l.Get("advisor.batteryOld");
        if (healthPercent >= 40) return _l.Get("advisor.batteryWeak");
        return _l.Get("advisor.batteryReplace");
    }
    #endregion


    #region Display Analysis
    public DisplayAssessment AnalyzeDisplay(int width, int height, int refreshRate, string panelType)
    {
        var resolution = $"{width}x{height}";
        var tier = DetermineDisplayTier(width, height, refreshRate, panelType);
        var useCases = GetDisplayUseCases(tier, refreshRate, width);
        var warnings = GetDisplayWarnings(width, height, refreshRate, panelType);
        var recommendation = GetDisplayRecommendation(tier);

        return new DisplayAssessment(
            Resolution: resolution,
            Width: width,
            Height: height,
            RefreshRate: refreshRate,
            PanelType: panelType,
            Tier: tier,
            UseCases: useCases,
            Warnings: warnings,
            Recommendation: recommendation,
            IsGoodForGaming: refreshRate >= 120 || (refreshRate >= 60 && width >= 1920),
            IsGoodForCreative: width >= 2560 && panelType.ToLower().Contains("ips"),
            IsHighRefreshRate: refreshRate >= 120,
            Is4K: width >= 3840
        );
    }

    private DisplayTier DetermineDisplayTier(int width, int height, int refreshRate, string panelType)
    {
        var panel = panelType.ToLower();
        var is4K = width >= 3840;
        var isQHD = width >= 2560;
        var isFHD = width >= 1920;
        var isOLED = panel.Contains("oled") || panel.Contains("amoled");
        var isIPS = panel.Contains("ips");
        
        if (is4K && isOLED && refreshRate >= 120) return DisplayTier.Premium;
        if ((is4K || (isQHD && refreshRate >= 165)) && (isOLED || isIPS)) return DisplayTier.HighEnd;
        if (isQHD && refreshRate >= 144) return DisplayTier.Gaming;
        if (isFHD && refreshRate >= 144) return DisplayTier.Gaming;
        if (isFHD && isIPS) return DisplayTier.Standard;
        if (isFHD) return DisplayTier.Basic;
        return DisplayTier.Low;
    }

    private List<string> GetDisplayUseCases(DisplayTier tier, int refreshRate, int width)
    {
        return tier switch
        {
            DisplayTier.Premium => new List<string>
            {
                _l.Get("advisor.display.usecase.colorcritical"),
                _l.Get("advisor.display.usecase.hdr"),
                _l.Get("advisor.display.usecase.cinema"),
                _l.Get("advisor.display.usecase.gaming4k")
            },
            DisplayTier.HighEnd => new List<string>
            {
                _l.Get("advisor.display.usecase.photoedit"),
                _l.Get("advisor.display.usecase.videoedit"),
                _l.Get("advisor.display.usecase.design"),
                _l.Get("advisor.display.usecase.gaming1440p")
            },
            DisplayTier.Gaming => new List<string>
            {
                _l.Get("advisor.display.usecase.esports"),
                _l.Get("advisor.display.usecase.fps"),
                _l.Get("advisor.display.usecase.smoothgaming")
            },
            DisplayTier.Standard => new List<string>
            {
                _l.Get("advisor.display.usecase.office"),
                _l.Get("advisor.display.usecase.browse"),
                _l.Get("advisor.display.usecase.video"),
                _l.Get("advisor.display.usecase.casualgaming")
            },
            DisplayTier.Basic => new List<string>
            {
                _l.Get("advisor.display.usecase.basicoffice"),
                _l.Get("advisor.display.usecase.browse"),
                _l.Get("advisor.display.usecase.video")
            },
            _ => new List<string>
            {
                _l.Get("advisor.display.usecase.basic"),
                _l.Get("advisor.display.usecase.text")
            }
        };
    }

    private List<string> GetDisplayWarnings(int width, int height, int refreshRate, string panelType)
    {
        var warnings = new List<string>();
        var panel = panelType.ToLower();
        
        if (width < 1920) warnings.Add(_l.Get("advisor.display.warn.lowres"));
        if (refreshRate < 60) warnings.Add(_l.Get("advisor.display.warn.lowrefresh"));
        if (panel.Contains("tn")) warnings.Add(_l.Get("advisor.display.warn.tn"));
        if (!panel.Contains("ips") && !panel.Contains("oled") && !panel.Contains("va"))
            warnings.Add(_l.Get("advisor.display.warn.unknownpanel"));
        
        return warnings;
    }

    private string GetDisplayRecommendation(DisplayTier tier)
    {
        return tier switch
        {
            DisplayTier.Premium => _l.Get("advisor.display.rec.excellent"),
            DisplayTier.HighEnd => _l.Get("advisor.display.rec.great"),
            DisplayTier.Gaming => _l.Get("advisor.display.rec.gaming"),
            DisplayTier.Standard => _l.Get("advisor.display.rec.good"),
            DisplayTier.Basic => _l.Get("advisor.display.rec.basic"),
            _ => _l.Get("advisor.display.rec.limited")
        };
    }
    #endregion

    #region Temperature Analysis
    public TemperatureAssessment AnalyzeTemperature(double cpuTempC, double gpuTempC, bool isUnderLoad)
    {
        var cpuStatus = GetTempStatus(cpuTempC, isUnderLoad, true);
        var gpuStatus = GetTempStatus(gpuTempC, isUnderLoad, false);
        var warnings = GetTempWarnings(cpuTempC, gpuTempC, isUnderLoad);
        var recommendation = GetTempRecommendation(cpuTempC, gpuTempC, isUnderLoad);
        var needsCooling = (isUnderLoad && (cpuTempC > 90 || gpuTempC > 85)) || 
                          (!isUnderLoad && (cpuTempC > 60 || gpuTempC > 50));

        return new TemperatureAssessment(
            CpuTempC: cpuTempC,
            GpuTempC: gpuTempC,
            IsUnderLoad: isUnderLoad,
            CpuStatus: cpuStatus,
            GpuStatus: gpuStatus,
            Warnings: warnings,
            Recommendation: recommendation,
            NeedsCoolingImprovement: needsCooling
        );
    }

    private string GetTempStatus(double tempC, bool isUnderLoad, bool isCpu)
    {
        if (isUnderLoad)
        {
            if (tempC < 70) return _l.Get("advisor.temp.status.excellent");
            if (tempC < 80) return _l.Get("advisor.temp.status.good");
            if (tempC < 90) return _l.Get("advisor.temp.status.warm");
            if (tempC < 95) return _l.Get("advisor.temp.status.hot");
            return _l.Get("advisor.temp.status.critical");
        }
        else
        {
            if (tempC < 45) return _l.Get("advisor.temp.status.excellent");
            if (tempC < 55) return _l.Get("advisor.temp.status.good");
            if (tempC < 65) return _l.Get("advisor.temp.status.warm");
            if (tempC < 75) return _l.Get("advisor.temp.status.hot");
            return _l.Get("advisor.temp.status.critical");
        }
    }

    private List<string> GetTempWarnings(double cpuTempC, double gpuTempC, bool isUnderLoad)
    {
        var warnings = new List<string>();
        
        if (isUnderLoad)
        {
            if (cpuTempC > 95) warnings.Add(_l.Get("advisor.temp.warn.cputhrottling"));
            else if (cpuTempC > 90) warnings.Add(_l.Get("advisor.temp.warn.cpuhot"));
            
            if (gpuTempC > 90) warnings.Add(_l.Get("advisor.temp.warn.gputhrottling"));
            else if (gpuTempC > 85) warnings.Add(_l.Get("advisor.temp.warn.gpuhot"));
        }
        else
        {
            // Idle temperature assessment (based on real-world expertise)
            if (cpuTempC > 70)
                warnings.Add("CPU idle >70°C — critical cooling issue, thermal paste likely dead or fan broken");
            else if (cpuTempC > 60)
                warnings.Add("CPU idle >60°C — thermal paste likely dried, needs servicing");
            else if (cpuTempC > 55)
                warnings.Add(_l.Get("advisor.temp.warn.cpuidlehigh"));
            
            if (gpuTempC > 55) warnings.Add(_l.Get("advisor.temp.warn.gpuidlehigh"));
        }
        
        // CPU vs GPU temperature delta check (asymmetric cooling detection)
        if (cpuTempC > 0 && gpuTempC > 0)
        {
            var delta = Math.Abs(cpuTempC - gpuTempC);
            if (delta > 30 && !isUnderLoad)
                warnings.Add($"CPU/GPU temp difference is {delta:F0}°C — possible asymmetric cooling issue");
        }
        
        return warnings;
    }

    private string GetTempRecommendation(double cpuTempC, double gpuTempC, bool isUnderLoad)
    {
        var maxTemp = Math.Max(cpuTempC, gpuTempC);
        
        if (isUnderLoad)
        {
            if (maxTemp < 75) return _l.Get("advisor.temp.rec.excellent");
            if (maxTemp < 85) return _l.Get("advisor.temp.rec.good");
            if (maxTemp < 92) return _l.Get("advisor.temp.rec.repaste");
            return _l.Get("advisor.temp.rec.coolingpad");
        }
        else
        {
            if (maxTemp < 50) return _l.Get("advisor.temp.rec.excellent");
            if (maxTemp < 60) return _l.Get("advisor.temp.rec.good");
            return _l.Get("advisor.temp.rec.checkfans");
        }
    }
    #endregion


    #region Overall Assessment
    public OverallAssessment AnalyzeOverall(CpuAssessment? cpu, RamAssessment? ram, StorageAssessment? storage, 
        GpuAssessment? gpu, BatteryAssessment? battery, DisplayAssessment? display)
    {
        var scores = new List<int>();
        var strengths = new List<string>();
        var weaknesses = new List<string>();
        var recommendations = new List<string>();
        var useCases = new List<string>();

        // CPU Analysis
        if (cpu != null)
        {
            scores.Add(cpu.PerformanceRating);
            // Never contradict "outdated CPU" with "modern high-performance CPU"
            if (!cpu.ShouldUpgrade && cpu.Generation >= 10)
            {
                if (cpu.Tier >= CpuTier.HighEnd) strengths.Add(_l.Get("advisor.overall.strength.cpu"));
                else if (cpu.Tier >= CpuTier.MidRange) strengths.Add(_l.Get("advisor.overall.strength.cpu.mid"));
            }
            if (cpu.ShouldUpgrade) weaknesses.Add(_l.Get("advisor.overall.weakness.cpu"));
        }

        // RAM Analysis
        if (ram != null)
        {
            scores.Add(ram.Tier switch { 
                RamTier.Professional => 100, 
                RamTier.HighEnd => 90, 
                RamTier.Standard => 75, 
                RamTier.Basic => 60, 
                _ => 40 
            });
            if (ram.Tier >= RamTier.HighEnd) strengths.Add(_l.Get("advisor.overall.strength.ram"));
            else if (ram.Tier >= RamTier.Standard || ram.TotalGB >= 16) strengths.Add(_l.Get("advisor.overall.strength.ram.mid"));
            // Only flag low RAM capacity weakness when total RAM is genuinely < 16 GB
            if (ram.TotalGB < 16 && ram.Tier <= RamTier.Basic) weaknesses.Add(_l.Get("advisor.overall.weakness.ram"));
        }

        // Storage Analysis
        if (storage != null)
        {
            scores.Add(storage.HealthPercent);
            if (storage.Tier >= StorageTier.HighEnd) strengths.Add(_l.Get("advisor.overall.strength.storage"));
            if (storage.ShouldReplace) weaknesses.Add(_l.Get("advisor.overall.weakness.storage"));
            if (storage.Type == StorageType.HDD) recommendations.Add(_l.Get("advisor.overall.rec.upgradessd"));
        }

        // GPU Analysis
        if (gpu != null)
        {
            scores.Add(gpu.Tier switch { 
                GpuTier.Flagship => 100, 
                GpuTier.HighEnd => 90, 
                GpuTier.MidRange => 75, 
                GpuTier.Budget => 60, 
                GpuTier.Integrated => 50,
                _ => 40 
            });
            if (gpu.Tier >= GpuTier.HighEnd) strengths.Add(_l.Get("advisor.overall.strength.gpu"));
            else if (gpu.Tier >= GpuTier.MidRange) strengths.Add(_l.Get("advisor.overall.strength.gpu.mid"));
            if (gpu.IsIntegrated) weaknesses.Add(_l.Get("advisor.overall.weakness.gpu"));
        }

        // Battery Analysis
        if (battery != null)
        {
            scores.Add((int)battery.HealthPercent);
            if (battery.Tier >= BatteryTier.Good) strengths.Add(_l.Get("advisor.overall.strength.battery"));
            if (battery.ShouldReplace) weaknesses.Add(_l.Get("advisor.overall.weakness.battery"));
            if (battery.Tier <= BatteryTier.Poor) recommendations.Add(_l.Get("advisor.overall.rec.replacebattery"));
        }

        // Display Analysis
        if (display != null)
        {
            scores.Add(display.Tier switch { DisplayTier.Premium => 100, DisplayTier.HighEnd => 90, DisplayTier.Gaming => 80, DisplayTier.Standard => 65, DisplayTier.Basic => 50, _ => 30 });
            if (display.Tier >= DisplayTier.HighEnd) strengths.Add(_l.Get("advisor.overall.strength.display"));
            if (display.Tier <= DisplayTier.Basic) weaknesses.Add(_l.Get("advisor.overall.weakness.display"));
        }

        var overallScore = scores.Count > 0 ? (int)scores.Average() : 0;
        var tier = DetermineOverallTier(overallScore, weaknesses.Count);
        var verdict = GetOverallVerdict(tier, cpu, ram, gpu);
        
        // Determine use cases
        var isGoodForGaming = (cpu?.IsGoodForGaming ?? false) && (gpu?.IsGoodForGaming ?? false) && (ram?.IsGoodForGaming ?? false);
        var isGoodForWork = (cpu?.IsGoodForWork ?? false) && (ram?.IsGoodForWork ?? false);
        var isGoodForCreative = (cpu?.IsGoodForCreative ?? false) && (gpu?.IsGoodForCreative ?? false) && (ram?.IsGoodForCreative ?? false);
        
        if (isGoodForGaming) useCases.Add(_l.Get("advisor.overall.usecase.gaming"));
        if (isGoodForWork) useCases.Add(_l.Get("advisor.overall.usecase.work"));
        if (isGoodForCreative) useCases.Add(_l.Get("advisor.overall.usecase.creative"));
        if (battery?.Tier >= BatteryTier.Good) useCases.Add(_l.Get("advisor.overall.usecase.portable"));
        if (useCases.Count == 0) useCases.Add(_l.Get("advisor.overall.usecase.basic"));

        var isWorthBuying = tier >= OverallTier.Average && weaknesses.Count <= 2;

        return new OverallAssessment(
            OverallScore: overallScore,
            Tier: tier,
            Verdict: verdict,
            Strengths: strengths,
            Weaknesses: weaknesses,
            Recommendations: recommendations,
            SuggestedUseCases: useCases,
            IsGoodForGaming: isGoodForGaming,
            IsGoodForWork: isGoodForWork,
            IsGoodForCreative: isGoodForCreative,
            IsWorthBuying: isWorthBuying
        );
    }

    private OverallTier DetermineOverallTier(int score, int weaknessCount)
    {
        if (score >= 85 && weaknessCount <= 1) return OverallTier.Excellent;
        if (score >= 70 && weaknessCount <= 2) return OverallTier.Good;
        if (score >= 55) return OverallTier.Average;
        if (score >= 40) return OverallTier.BelowAverage;
        return OverallTier.Poor;
    }

    private string GetOverallVerdict(OverallTier tier, CpuAssessment? cpu, RamAssessment? ram, GpuAssessment? gpu)
    {
        // 1. Bottleneck check first (Critical insights)
        if (cpu != null && cpu.Tier >= CpuTier.MidRange)
        {
            // High CPU but low RAM
            if (ram != null && ram.TotalGB < 16 && cpu.Tier >= CpuTier.HighEnd)
                return _l.Get("advisor.overall.verdict.unbalancedRam");
            
            // High end CPU with integrated graphics (unless it's Apple Silicon which handles it well)
            bool isApple = cpu.CpuName.ToLower().Contains("apple") || cpu.CpuName.ToLower().Contains("m1") || cpu.CpuName.ToLower().Contains("m2") || cpu.CpuName.ToLower().Contains("m3");
            if (cpu.Tier >= CpuTier.HighEnd && (gpu == null || gpu.IsIntegrated) && !isApple)
                 return _l.Get("advisor.overall.verdict.unbalancedGpu");
        }

        // 2. Specialized profiles for good machines
        if (tier >= OverallTier.Good)
        {
            if (gpu != null && gpu.Tier >= GpuTier.HighEnd && cpu != null && cpu.Tier >= CpuTier.HighEnd)
                return _l.Get("advisor.overall.verdict.gamingBeast");
            
            if (cpu != null && cpu.Tier >= CpuTier.HighEnd && ram != null && ram.TotalGB >= 32)
                return _l.Get("advisor.overall.verdict.workstation");
        }

        // 3. Fallback to standard tiered verdicts
        return tier switch
        {
            OverallTier.Excellent => _l.Get("advisor.overall.verdict.excellent"),
            OverallTier.Good => _l.Get("advisor.overall.verdict.good"),
            OverallTier.Average => _l.Get("advisor.overall.verdict.average"),
            OverallTier.BelowAverage => _l.Get("advisor.overall.verdict.belowaverage"),
            _ => _l.Get("advisor.overall.verdict.poor")
        };
    }
    #endregion

    #region Thermal Throttling Detection
    /// <summary>
    /// Detect thermal throttling by comparing current clock speed vs base clock.
    /// Delegates to CpuThrottleCheckService.EvaluateQuickThrottle — the shared,
    /// temperature-gated tier logic (single source of truth for throttle
    /// verdicts across stress test, temperature monitor, and advisor).
    /// </summary>
    public static (bool IsThrottling, string Severity, string? Warning) DetectThermalThrottling(
        float baseClockMhz, float currentClockMhz, float cpuTempC)
        => CpuThrottleCheckService.EvaluateQuickThrottle(baseClockMhz, currentClockMhz, cpuTempC);
    #endregion

    #region Lid / Hinge Sensor Detection
    /// <summary>
    /// Detect lid sensor, accelerometer (for convertibles), and hinge reliability off-thread.
    /// </summary>
    public static Task<LidSensorInfo> DetectLidSensorAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(DetectLidSensor, cancellationToken);
    }

    /// <summary>
    /// Detect lid sensor, accelerometer (for convertibles), and hinge reliability.
    /// </summary>
    public static LidSensorInfo DetectLidSensor()
    {
        bool hasLidSensor = false;
        bool hasAccelerometer = false;
        bool isConvertible = false;
        string? warning = null;

        try
        {
            // Check lid sensor reliability via registry
            using var powerKey = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Power");
            if (powerKey != null)
            {
                var lidReliable = powerKey.GetValue("LidNotifyReliable");
                hasLidSensor = true; // If the key exists, lid sensor is present
                if (lidReliable is int val && val == 0)
                    warning = "⚠️ Lid sensor reported as unreliable — hinge sensor may be damaged or disconnected";
            }
        }
        catch { /* Registry not accessible */ }

        try
        {
            // Check for accelerometer/gyroscope via WMI (convertible detection)
            using var searcher = new System.Management.ManagementObjectSearcher(
                "SELECT DeviceID FROM Win32_PnPEntity WHERE Name LIKE '%Accelerometer%' OR Name LIKE '%Gyroscope%' OR Name LIKE '%Sensor Hub%'");
            using var results = searcher.Get();
            hasAccelerometer = results.Count > 0;
            
            // Check for convertible/tablet mode capability
            using var chassisSearcher = new System.Management.ManagementObjectSearcher(
                "SELECT ChassisTypes FROM Win32_SystemEnclosure");
            using var chassisResults = chassisSearcher.Get();
            foreach (System.Management.ManagementObject obj in chassisResults)
            {
                using (obj)
                {
                    var types = obj["ChassisTypes"] as ushort[];
                    if (types != null)
                    {
                        // Type 31 = Convertible, 32 = Detachable
                        isConvertible = types.Any(t => t == 31 || t == 32);
                    }
                }
            }
        }
        catch { /* WMI query failed */ }

        if (!hasLidSensor)
            warning = "ℹ️ Lid sensor not detected — lid close/open actions may not trigger sleep";

        return new LidSensorInfo(hasLidSensor, hasAccelerometer, isConvertible, warning);
    }
    #endregion
}
