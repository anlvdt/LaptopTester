using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaptopTesterPro.Core.Models;
using LaptopTesterPro.Core.Services;
using LaptopTesterPro.UI.Views;
using System.Collections.ObjectModel;

namespace LaptopTesterPro.UI.ViewModels;

public partial class GameCompatibilityViewModel : ObservableObject
{
    private readonly IGameCompatibilityService _gameService;
    private readonly IHardwareService? _hardwareService;
    private readonly ILocalizationService? _localization;
    private readonly IAIAdvisorService? _aiAdvisor;
    private bool _hardwareInfoLoaded = false;
    private readonly SemaphoreSlim _loadLock = new(1, 1);

    private string L(string key) => _localization?.Get(key) ?? key;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _cpuName = "";

    [ObservableProperty]
    private string _gpuName = "";

    [ObservableProperty]
    private int _ramGB;

    [ObservableProperty]
    private int _storageGB;

    [ObservableProperty]
    private int _cpuScore;

    [ObservableProperty]
    private int _gpuScore;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private int _playableCount;

    [ObservableProperty]
    private int _totalGames;

    [ObservableProperty]
    private string _selectedCategory = "All";

    // AI vs Expert Advice visibility
    public bool IsAiConfigured => _aiAdvisor?.IsConfigured ?? false;
    public bool ShowExpertAdvice => !IsAiConfigured;

    // AI Advisor
    [ObservableProperty]
    private string _aiAdvice = "";

    [ObservableProperty]
    private bool _hasAiAdvice;

    [ObservableProperty]
    private bool _isAiAnalyzing;

    [ObservableProperty]
    private List<AiAdviceSection> _aiSections = new();

    public bool HasAiSections => AiSections?.Count > 0;

    partial void OnAiSectionsChanged(List<AiAdviceSection> value) => OnPropertyChanged(nameof(HasAiSections));


    public ObservableCollection<GameCompatibilityResult> AllResults { get; } = new();
    public ObservableCollection<GameCompatibilityResult> FilteredResults { get; } = new();
    public ObservableCollection<string> Categories { get; } = new()
    {
        "All", "MOBA", "FPS", "Battle Royale", "Action RPG", "MMORPG", 
        "Sandbox", "Racing", "Rhythm", "Strategy", "Sports", "Web Game", "Action"
    };

    public GameCompatibilityViewModel() : this(null!, null, null, null) { }

    public GameCompatibilityViewModel(IGameCompatibilityService gameService, IHardwareService? hardwareService, 
        ILocalizationService? localization = null, IAIAdvisorService? aiAdvisor = null)
    {
        _gameService = gameService;
        _hardwareService = hardwareService;
        _localization = localization;
        _aiAdvisor = aiAdvisor;
        
        StatusMessage = L("gamecompat.clickEvaluate");
        TotalGames = VietnamPopularGames.GetAll().Count;
        
        // Auto-load hardware info
        _ = LoadHardwareInfoAsync();
    }

    private async Task LoadHardwareInfoAsync()
    {
        // Prevent multiple simultaneous loads
        await _loadLock.WaitAsync();
        try
        {
            if (_hardwareInfoLoaded) return;

            IsLoading = true;
            StatusMessage = L("gamecompat.loadingHardware");

            try
            {
                if (_hardwareService == null)
                {
                    StatusMessage = string.Format(L("common.serviceUnavailable"), "Hardware");
                    IsLoading = false;
                    return;
                }

                var cpuInfo = await _hardwareService.GetCpuInfoAsync();
                var gpuList = await _hardwareService.GetGpuInfoAsync();
                var ramInfo = await _hardwareService.GetRamInfoAsync();
                
                CpuName = cpuInfo.Name;
                GpuName = gpuList.FirstOrDefault()?.Name ?? "Unknown GPU";
                RamGB = (int)(ramInfo.TotalCapacity / 1024 / 1024 / 1024);
                StorageGB = 500; // Default, user can adjust

                // Estimate scores
                CpuScore = _gameService.EstimateCpuScore(CpuName);
                GpuScore = _gameService.EstimateGpuScore(GpuName);

                _hardwareInfoLoaded = true;
                StatusMessage = string.Format(L("gamecompat.scoreInfo"), CpuScore.ToString("N0"), GpuScore.ToString("N0"));
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }
        finally
        {
            _loadLock.Release();
        }
    }

    [RelayCommand]
    private async Task EvaluateGamesAsync()
    {
        IsLoading = true;
        StatusMessage = L("gamecompat.evaluating");

        try
        {
            // Ensure hardware info is loaded and scores are calculated
            if (CpuScore == 0 || GpuScore == 0)
            {
                StatusMessage = L("gamecompat.readingHardware");
                await LoadHardwareInfoAsync();
            }

            // Double-check scores are valid
            if (CpuScore == 0)
            {
                CpuScore = _gameService.EstimateCpuScore(CpuName);
            }
            if (GpuScore == 0)
            {
                GpuScore = _gameService.EstimateGpuScore(GpuName);
            }

            StatusMessage = L("gamecompat.evaluating");

            await Task.Run(() =>
            {
                var results = _gameService.EvaluateAllGames(CpuScore, GpuScore, RamGB, StorageGB);
                
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    AllResults.Clear();
                    foreach (var result in results)
                    {
                        AllResults.Add(result);
                    }
                    
                    PlayableCount = results.Count(r => r.Playability >= GamePlayability.Playable);
                    ApplyFilter();
                });
            });

            StatusMessage = string.Format(L("gamecompat.canPlay"), PlayableCount, TotalGames);
            
            // Get AI Advice asynchronously
            _ = GetAiAdviceAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task GetAiAdviceAsync()
    {
        if (_aiAdvisor == null)
        {
            AiAdvice = L("ai.serviceNotAvailable");
            HasAiAdvice = false;
            return;
        }
        
        if (!_aiAdvisor.IsConfigured)
        {
            AiAdvice = L("ai.notConfigured");
            HasAiAdvice = false;
            return;
        }

        IsAiAnalyzing = true;
        AiAdvice = L("ai.analyzing");
        AiSections = new List<AiAdviceSection>();

        try
        {
            // Get top playable and not playable games
            var topPlayable = AllResults
                .Where(r => r.Playability >= GamePlayability.Playable)
                .OrderByDescending(r => r.Playability)
                .Take(10)
                .Select(r => r.GameName)
                .ToList();
            
            var notPlayable = AllResults
                .Where(r => r.Playability < GamePlayability.Playable)
                .Take(5)
                .Select(r => r.GameName)
                .ToList();

            var result = await _aiAdvisor.AnalyzeGameCompatibilityAsync(
                CpuName, CpuScore, GpuName, GpuScore, RamGB,
                PlayableCount, TotalGames, topPlayable, notPlayable);

            if (result.Success)
            {
                AiAdvice = result.RawResponse;
                AiSections = ParseAiSections(result.RawResponse);
                HasAiAdvice = true;
            }
            else
            {
                AiAdvice = string.Format(L("common.errorFormat"), result.ErrorMessage);
                HasAiAdvice = false;
            }
        }
        catch (Exception ex)
        {
            AiAdvice = string.Format(L("common.errorFormat"), ex.Message);
            HasAiAdvice = false;
        }
        finally
        {
            IsAiAnalyzing = false;
        }
    }

    private List<AiAdviceSection> ParseAiSections(string rawResponse)
    {
        var sections = new List<AiAdviceSection>();
        if (string.IsNullOrWhiteSpace(rawResponse)) return sections;

        var sectionPatterns = new Dictionary<string, (string Icon, string Title, string Color)>
        {
            { "[DANH GIA TONG QUAN]", ("\uE7FC", "ĐÁNH GIÁ TỔNG QUAN", "Info") },
            { "[ĐÁNH GIÁ TỔNG QUAN]", ("\uE7FC", "ĐÁNH GIÁ TỔNG QUAN", "Info") },
            { "[GAME PHU HOP]", ("\uE7FC", "GAME PHÙ HỢP", "Success") },
            { "[GAME PHÙ HỢP]", ("\uE7FC", "GAME PHÙ HỢP", "Success") },
            { "[GAME KHONG PHU HOP]", ("\uE711", "GAME KHÔNG PHÙ HỢP", "Warning") },
            { "[GAME KHÔNG PHÙ HỢP]", ("\uE711", "GAME KHÔNG PHÙ HỢP", "Warning") },
            { "[NANG CAP DE XUAT]", ("\uE74A", "NÂNG CẤP ĐỀ XUẤT", "Info") },
            { "[NÂNG CẤP ĐỀ XUẤT]", ("\uE74A", "NÂNG CẤP ĐỀ XUẤT", "Info") },
            { "[LUU Y KHI CHOI GAME]", ("\uE7BA", "LƯU Ý KHI CHƠI GAME", "Warning") },
            { "[LƯU Ý KHI CHƠI GAME]", ("\uE7BA", "LƯU Ý KHI CHƠI GAME", "Warning") },
            { "[KHUYEN NGHI]", ("\uE7C1", "KHUYẾN NGHỊ", "Success") },
            { "[KHUYẾN NGHỊ]", ("\uE7C1", "KHUYẾN NGHỊ", "Success") },
        };

        var lines = rawResponse.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        AiAdviceSection? currentSection = null;
        var contentBuilder = new System.Text.StringBuilder();

        foreach (var line in lines)
        {
            var trimmedLine = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmedLine)) continue;

            bool isNewSection = false;
            foreach (var pattern in sectionPatterns)
            {
                if (trimmedLine.ToUpper().Contains(pattern.Key))
                {
                    if (currentSection != null)
                    {
                        currentSection.Content = contentBuilder.ToString().Trim();
                        if (!string.IsNullOrWhiteSpace(currentSection.Content))
                            sections.Add(currentSection);
                    }

                    currentSection = new AiAdviceSection
                    {
                        Icon = pattern.Value.Icon,
                        Title = pattern.Value.Title,
                        IconColor = pattern.Value.Color
                    };
                    contentBuilder.Clear();
                    isNewSection = true;
                    break;
                }
            }

            if (!isNewSection && currentSection != null)
            {
                var cleanLine = trimmedLine.Replace("**", "").Replace("*", "").TrimStart('-', ' ');
                if (!string.IsNullOrWhiteSpace(cleanLine))
                    contentBuilder.AppendLine(cleanLine);
            }
        }

        if (currentSection != null)
        {
            currentSection.Content = contentBuilder.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(currentSection.Content))
                sections.Add(currentSection);
        }

        return sections;
    }

    [RelayCommand]
    private void FilterByCategory(string category)
    {
        SelectedCategory = category;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        FilteredResults.Clear();
        
        var filtered = SelectedCategory == "All" 
            ? AllResults 
            : AllResults.Where(r => r.Category == SelectedCategory);
        
        foreach (var result in filtered)
        {
            FilteredResults.Add(result);
        }
    }

    [RelayCommand]
    private void RefreshScores()
    {
        CpuScore = _gameService.EstimateCpuScore(CpuName);
        GpuScore = _gameService.EstimateGpuScore(GpuName);
        StatusMessage = $"CPU: {CpuScore:N0} pts | GPU: {GpuScore:N0} pts";
    }

    partial void OnSelectedCategoryChanged(string value)
    {
        ApplyFilter();
    }
}
