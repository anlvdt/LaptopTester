using System.Text;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Centralized AI response parser that handles both Vietnamese and English section headers.
/// Replaces 6 duplicated ParseAiSections implementations across ViewModels.
/// </summary>
public static class AiResponseParser
{
    /// <summary>
    /// Parsed section from AI response
    /// </summary>
    public class Section
    {
        public string Icon { get; set; } = "";
        public string Title { get; set; } = "";
        public string Content { get; set; } = "";
        public string IconColor { get; set; } = "Info";
    }

    // All known section patterns: Vietnamese + English + no-diacritics variants
    // Organized by semantic meaning, each group maps to same icon/color
    private static readonly Dictionary<string, (string Icon, string Title, string Color)> SectionPatterns = new()
    {
        // ===== OVERALL ASSESSMENT =====
        { "NHẬN XÉT TỔNG THỂ", ("\uE735", "OVERALL ASSESSMENT", "Warning") },
        { "NHAN XET TONG THE", ("\uE735", "OVERALL ASSESSMENT", "Warning") },
        { "OVERALL ASSESSMENT", ("\uE735", "OVERALL ASSESSMENT", "Warning") },
        { "ĐÁNH GIÁ TỔNG QUAN", ("\uE735", "OVERALL ASSESSMENT", "Warning") },
        { "DANH GIA TONG QUAN", ("\uE735", "OVERALL ASSESSMENT", "Warning") },
        { "ĐÁNH GIÁ TỔNG THỂ", ("\uE735", "OVERALL ASSESSMENT", "Warning") },
        { "DANH GIA TONG THE", ("\uE735", "OVERALL ASSESSMENT", "Warning") },
        { "ĐIỂM TỔNG THỂ", ("\uE735", "OVERALL SCORE", "Warning") },
        { "DIEM TONG THE", ("\uE735", "OVERALL SCORE", "Warning") },
        { "OVERALL SCORE", ("\uE735", "OVERALL SCORE", "Warning") },

        // ===== CATEGORY / TIER =====
        { "PHÂN LOẠI", ("\uE946", "CATEGORY", "Info") },
        { "PHAN LOAI", ("\uE946", "CATEGORY", "Info") },
        { "CATEGORY", ("\uE946", "CATEGORY", "Info") },
        { "PHÂN KHÚC", ("\uE946", "CATEGORY", "Info") },
        { "PHAN KHUC", ("\uE946", "CATEGORY", "Info") },

        // ===== PERFORMANCE =====
        { "PHÂN TÍCH HIỆU NĂNG", ("\uE9D9", "PERFORMANCE ANALYSIS", "Info") },
        { "PHAN TICH HIEU NANG", ("\uE9D9", "PERFORMANCE ANALYSIS", "Info") },
        { "PERFORMANCE ANALYSIS", ("\uE9D9", "PERFORMANCE ANALYSIS", "Info") },
        { "HIỆU NĂNG THỰC TẾ", ("\uE9D9", "ACTUAL PERFORMANCE", "Info") },
        { "HIEU NANG THUC TE", ("\uE9D9", "ACTUAL PERFORMANCE", "Info") },
        { "HIỆU NĂNG", ("\uE9F5", "PERFORMANCE", "Success") },
        { "HIEU NANG", ("\uE9F5", "PERFORMANCE", "Success") },
        { "PERFORMANCE", ("\uE9F5", "PERFORMANCE", "Success") },

        // ===== STATUS / CONDITION =====
        { "TÌNH TRẠNG NHIỆT", ("\uE9CA", "THERMAL STATUS", "Info") },
        { "TINH TRANG NHIET", ("\uE9CA", "THERMAL STATUS", "Info") },
        { "THERMAL STATUS", ("\uE9CA", "THERMAL STATUS", "Info") },
        { "TÌNH TRẠNG", ("\uE73E", "STATUS", "Success") },
        { "TINH TRANG", ("\uE73E", "STATUS", "Success") },
        { "STATUS", ("\uE73E", "STATUS", "Success") },

        // ===== HEALTH =====
        { "SỨC KHỎE", ("\uE95E", "HEALTH", "Success") },
        { "SUC KHOE", ("\uE95E", "HEALTH", "Success") },
        { "HEALTH", ("\uE95E", "HEALTH", "Success") },

        // ===== SUITABLE FOR / USE CASES =====
        { "MỤC ĐÍCH SỬ DỤNG", ("\uE821", "USE CASES", "Info") },
        { "MUC DICH SU DUNG", ("\uE821", "USE CASES", "Info") },
        { "USE CASES", ("\uE821", "USE CASES", "Info") },
        { "CÔNG VIỆC PHÙ HỢP", ("\uE821", "SUITABLE FOR", "Success") },
        { "CONG VIEC PHU HOP", ("\uE821", "SUITABLE FOR", "Success") },
        { "SUITABLE FOR", ("\uE821", "SUITABLE FOR", "Success") },
        { "PHÙ HỢP CHO", ("\uE821", "SUITABLE FOR", "Info") },
        { "PHU HOP CHO", ("\uE821", "SUITABLE FOR", "Info") },

        // ===== PROS / STRENGTHS =====
        { "ƯU ĐIỂM CHI TIẾT", ("\uE73E", "DETAILED PROS", "Success") },
        { "UU DIEM CHI TIET", ("\uE73E", "DETAILED PROS", "Success") },
        { "DETAILED PROS", ("\uE73E", "DETAILED PROS", "Success") },
        { "ƯU ĐIỂM", ("\uE73E", "PROS", "Success") },
        { "UU DIEM", ("\uE73E", "PROS", "Success") },
        { "ĐIỂM MẠNH", ("\uE73E", "STRENGTHS", "Success") },
        { "DIEM MANH", ("\uE73E", "STRENGTHS", "Success") },

        // ===== WARNINGS / LIMITATIONS =====
        { "HẠN CHẾ & CẢNH BÁO", ("\uE7BA", "LIMITATIONS & WARNINGS", "Warning") },
        { "HAN CHE & CANH BAO", ("\uE7BA", "LIMITATIONS & WARNINGS", "Warning") },
        { "HẠN CHẾ & LƯU Ý", ("\uE7BA", "LIMITATIONS & NOTES", "Warning") },
        { "HAN CHE & LUU Y", ("\uE7BA", "LIMITATIONS & NOTES", "Warning") },
        { "LIMITATIONS & NOTES", ("\uE7BA", "LIMITATIONS & NOTES", "Warning") },
        { "HẠN CHẾ", ("\uE7BA", "LIMITATIONS", "Warning") },
        { "HAN CHE", ("\uE7BA", "LIMITATIONS", "Warning") },
        { "LIMITATIONS", ("\uE7BA", "LIMITATIONS", "Warning") },
        { "CẢNH BÁO", ("\uE7BA", "WARNINGS", "Warning") },
        { "CANH BAO", ("\uE7BA", "WARNINGS", "Warning") },
        { "WARNINGS", ("\uE7BA", "WARNINGS", "Warning") },
        { "LƯU Ý KHI CHƠI GAME", ("\uE7BA", "GAMING NOTES", "Warning") },
        { "LUU Y KHI CHOI GAME", ("\uE7BA", "GAMING NOTES", "Warning") },
        { "LƯU Ý", ("\uE7BA", "NOTES", "Warning") },
        { "LUU Y", ("\uE7BA", "NOTES", "Warning") },

        // ===== RECOMMENDATION / ADVICE =====
        { "LỜI KHUYÊN ĐẦU TƯ", ("\uE7C1", "INVESTMENT ADVICE", "Info") },
        { "LOI KHUYEN DAU TU", ("\uE7C1", "INVESTMENT ADVICE", "Info") },
        { "INVESTMENT ADVICE", ("\uE7C1", "INVESTMENT ADVICE", "Info") },
        { "TƯ VẤN MUA SẮM", ("\uE7C1", "BUYING ADVICE", "Success") },
        { "TU VAN MUA SAM", ("\uE7C1", "BUYING ADVICE", "Success") },
        { "BUYING ADVICE", ("\uE7C1", "BUYING ADVICE", "Success") },
        { "KHUYẾN NGHỊ MUA", ("\uE7C1", "BUY RECOMMENDATION", "Success") },
        { "KHUYEN NGHI MUA", ("\uE7C1", "BUY RECOMMENDATION", "Success") },
        { "KHUYẾN NGHỊ", ("\uE7C1", "RECOMMENDATION", "Success") },
        { "KHUYEN NGHI", ("\uE7C1", "RECOMMENDATION", "Success") },
        { "RECOMMENDATION", ("\uE7C1", "RECOMMENDATION", "Success") },
        { "LỜI KHUYÊN", ("\uE7C1", "ADVICE", "Success") },
        { "LOI KHUYEN", ("\uE7C1", "ADVICE", "Success") },
        { "KẾT LUẬN", ("\uE7C1", "CONCLUSION", "Success") },
        { "KET LUAN", ("\uE7C1", "CONCLUSION", "Success") },
        { "CONCLUSION", ("\uE7C1", "CONCLUSION", "Success") },

        // ===== UPGRADE =====
        { "NÂNG CẤP ĐỀ XUẤT", ("\uE74A", "SUGGESTED UPGRADES", "Info") },
        { "NANG CAP DE XUAT", ("\uE74A", "SUGGESTED UPGRADES", "Info") },
        { "NÂNG CẤP", ("\uE74A", "UPGRADE", "Info") },
        { "NANG CAP", ("\uE74A", "UPGRADE", "Info") },
        { "UPGRADE", ("\uE74A", "UPGRADE", "Info") },
        { "SUGGESTED UPGRADES", ("\uE74A", "SUGGESTED UPGRADES", "Info") },

        // ===== GAMING / CAPABILITY =====
        { "KHẢ NĂNG GAMING", ("\uE7FC", "GAMING CAPABILITY", "Info") },
        { "KHA NANG GAMING", ("\uE7FC", "GAMING CAPABILITY", "Info") },
        { "CAPABILITY", ("\uE7FC", "CAPABILITY", "Info") },
        { "GAME PHÙ HỢP", ("\uE7FC", "COMPATIBLE GAMES", "Success") },
        { "GAME PHU HOP", ("\uE7FC", "COMPATIBLE GAMES", "Success") },
        { "GAME KHÔNG PHÙ HỢP", ("\uE711", "INCOMPATIBLE GAMES", "Warning") },
        { "GAME KHONG PHU HOP", ("\uE711", "INCOMPATIBLE GAMES", "Warning") },
        { "GAMING", ("\uE7FC", "GAMING", "Info") },

        // ===== CREATIVE WORK =====
        { "CÔNG VIỆC SÁNG TẠO", ("\uE8D4", "CREATIVE WORK", "Info") },
        { "CONG VIEC SANG TAO", ("\uE8D4", "CREATIVE WORK", "Info") },
        { "CREATIVE WORK", ("\uE8D4", "CREATIVE WORK", "Info") },

        // ===== PRICE / VALUE =====
        { "CHI PHÍ ƯỚC TÍNH", ("\uE8C7", "ESTIMATED COST", "Info") },
        { "CHI PHI UOC TINH", ("\uE8C7", "ESTIMATED COST", "Info") },
        { "GIÁ TRỊ ƯỚC TÍNH", ("\uE8C7", "ESTIMATED VALUE", "Info") },
        { "GIA TRI UOC TINH", ("\uE8C7", "ESTIMATED VALUE", "Info") },
        { "ESTIMATED VALUE", ("\uE8C7", "ESTIMATED VALUE", "Info") },
        { "CHI PHÍ THAY PIN", ("\uE8C7", "BATTERY REPLACEMENT COST", "Warning") },
        { "CHI PHI THAY PIN", ("\uE8C7", "BATTERY REPLACEMENT COST", "Warning") },
        { "GIÁ HỢP LÝ", ("\uE8C7", "FAIR PRICE", "Info") },
        { "GIA HOP LY", ("\uE8C7", "FAIR PRICE", "Info") },

        // ===== BATTERY-SPECIFIC =====
        { "TUỔI THỌ CÒN LẠI", ("\uE823", "REMAINING LIFESPAN", "Info") },
        { "TUOI THO CON LAI", ("\uE823", "REMAINING LIFESPAN", "Info") },
        { "REMAINING LIFESPAN", ("\uE823", "REMAINING LIFESPAN", "Info") },
        { "THỜI LƯỢNG SỬ DỤNG", ("\uE121", "USAGE TIME", "Info") },
        { "THOI LUONG SU DUNG", ("\uE121", "USAGE TIME", "Info") },

        // ===== TEMPERATURE-SPECIFIC =====
        { "HỆ THỐNG TẢN NHIỆT", ("\uE9D9", "COOLING SYSTEM", "Info") },
        { "HE THONG TAN NHIET", ("\uE9D9", "COOLING SYSTEM", "Info") },
        { "COOLING SYSTEM", ("\uE9D9", "COOLING SYSTEM", "Info") },

        // ===== HARDWARE COMPONENTS =====
        { "CPU", ("\uE950", "CPU", "Success") },
        { "GPU", ("\uE7F4", "GPU", "Warning") },
        { "RAM", ("\uE964", "RAM", "Success") },
        { "SSD", ("\uEDA2", "SSD", "Info") },
        { "NHIỆT ĐỘ", ("\uE9CA", "TEMPERATURE", "Info") },
        { "NHIET DO", ("\uE9CA", "TEMPERATURE", "Info") },
        { "TEMPERATURE", ("\uE9CA", "TEMPERATURE", "Info") },
    };

    private static readonly List<(string Key, (string Icon, string Title, string Color) Value)> OrderedSectionPatterns =
        SectionPatterns
            .OrderByDescending(kv => kv.Key.Length)
            .Select(kv => (kv.Key.ToUpperInvariant(), kv.Value))
            .ToList();

    /// <summary>
    /// Parse AI response into structured sections.
    /// Matches section patterns only on heading-like lines ([...], **...**, ###, or short lines <= 40 chars)
    /// using longest key first with word boundaries so ordinary sentences containing "CPU"/"RAM" aren't treated as headers.
    /// </summary>
    public static List<Section> Parse(string rawResponse)
    {
        var sections = new List<Section>();
        if (string.IsNullOrWhiteSpace(rawResponse)) return sections;

        var lines = rawResponse.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Section? currentSection = null;
        var contentBuilder = new StringBuilder();

        foreach (var line in lines)
        {
            var trimmedLine = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmedLine)) continue;

            bool isNewSection = false;
            if (IsHeadingLikeLine(trimmedLine))
            {
                // Clean header for matching: remove [, ], #, ★, **, :
                var cleanHeader = trimmedLine.ToUpperInvariant()
                    .Replace("[", "").Replace("]", "")
                    .Replace("#", "")
                    .Replace("★", "").Replace("**", "")
                    .Replace(":", "").Trim();

                foreach (var pattern in OrderedSectionPatterns)
                {
                    if (ContainsWordBoundary(cleanHeader, pattern.Key))
                    {
                        // Save previous section
                        if (currentSection != null)
                        {
                            currentSection.Content = contentBuilder.ToString().Trim();
                            if (!string.IsNullOrWhiteSpace(currentSection.Content))
                                sections.Add(currentSection);
                        }

                        currentSection = new Section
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
            }

            if (!isNewSection && currentSection != null)
            {
                // Clean up markdown formatting and bullet points
                var cleanLine = trimmedLine
                    .Replace("**", "").Replace("*", "")
                    .TrimStart('-', '+', ' ');
                if (!string.IsNullOrWhiteSpace(cleanLine))
                    contentBuilder.AppendLine(cleanLine);
            }
        }

        // Add last section
        if (currentSection != null)
        {
            currentSection.Content = contentBuilder.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(currentSection.Content))
                sections.Add(currentSection);
        }

        return sections;
    }

    private static bool IsHeadingLikeLine(string trimmedLine)
    {
        if (trimmedLine.StartsWith('[') &&
            (trimmedLine.EndsWith(']') || trimmedLine.EndsWith("]:", StringComparison.Ordinal)))
        {
            return true;
        }

        if (trimmedLine.StartsWith("**", StringComparison.Ordinal) &&
            trimmedLine.TrimEnd(':').EndsWith("**", StringComparison.Ordinal))
        {
            return true;
        }

        if (trimmedLine.StartsWith('#'))
        {
            return true;
        }

        if (trimmedLine.Length <= 40)
        {
            // Exclude bulleted body lines and sentences ending with sentence punctuation.
            if (trimmedLine.StartsWith("- ", StringComparison.Ordinal) ||
                trimmedLine.StartsWith("+ ", StringComparison.Ordinal) ||
                trimmedLine.StartsWith("* ", StringComparison.Ordinal) ||
                trimmedLine.StartsWith("•", StringComparison.Ordinal))
            {
                return false;
            }

            if (trimmedLine.EndsWith('.') || trimmedLine.EndsWith('!') || trimmedLine.EndsWith('?'))
            {
                return false;
            }

            return true;
        }

        return false;
    }

    private static bool ContainsWordBoundary(string text, string key)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(key))
            return false;

        int start = 0;
        while (start <= text.Length - key.Length)
        {
            int idx = text.IndexOf(key, start, StringComparison.Ordinal);
            if (idx < 0) return false;

            bool leftOk = idx == 0 || !char.IsLetterOrDigit(text[idx - 1]);
            int afterIdx = idx + key.Length;
            bool rightOk = afterIdx >= text.Length || !char.IsLetterOrDigit(text[afterIdx]);
            if (leftOk && rightOk)
                return true;

            start = idx + 1;
        }

        return false;
    }
}
