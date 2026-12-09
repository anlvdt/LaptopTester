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
    // Organized by semantic meaning, each group maps to same icon/color (universal Unicode glyphs, WinPE-safe)
    private static readonly Dictionary<string, (string Icon, string Title, string Color)> SectionPatterns = new()
    {
        // ===== OVERALL ASSESSMENT =====
        { "NHẬN XÉT TỔNG THỂ", ("★", "OVERALL ASSESSMENT", "Warning") },
        { "NHAN XET TONG THE", ("★", "OVERALL ASSESSMENT", "Warning") },
        { "OVERALL ASSESSMENT", ("★", "OVERALL ASSESSMENT", "Warning") },
        { "ĐÁNH GIÁ TỔNG QUAN", ("★", "OVERALL ASSESSMENT", "Warning") },
        { "DANH GIA TONG QUAN", ("★", "OVERALL ASSESSMENT", "Warning") },
        { "ĐÁNH GIÁ TỔNG THỂ", ("★", "OVERALL ASSESSMENT", "Warning") },
        { "DANH GIA TONG THE", ("★", "OVERALL ASSESSMENT", "Warning") },
        { "ĐIỂM TỔNG THỂ", ("★", "OVERALL SCORE", "Warning") },
        { "DIEM TONG THE", ("★", "OVERALL SCORE", "Warning") },
        { "OVERALL SCORE", ("★", "OVERALL SCORE", "Warning") },

        // ===== CATEGORY / TIER =====
        { "PHÂN LOẠI", ("ℹ", "CATEGORY", "Info") },
        { "PHAN LOAI", ("ℹ", "CATEGORY", "Info") },
        { "CATEGORY", ("ℹ", "CATEGORY", "Info") },
        { "PHÂN KHÚC", ("ℹ", "CATEGORY", "Info") },
        { "PHAN KHUC", ("ℹ", "CATEGORY", "Info") },

        // ===== PERFORMANCE =====
        { "PHÂN TÍCH HIỆU NĂNG", ("📊", "PERFORMANCE ANALYSIS", "Info") },
        { "PHAN TICH HIEU NANG", ("📊", "PERFORMANCE ANALYSIS", "Info") },
        { "PERFORMANCE ANALYSIS", ("📊", "PERFORMANCE ANALYSIS", "Info") },
        { "HIỆU NĂNG THỰC TẾ", ("📊", "ACTUAL PERFORMANCE", "Info") },
        { "HIEU NANG THUC TE", ("📊", "ACTUAL PERFORMANCE", "Info") },
        { "HIỆU NĂNG", ("⚡", "PERFORMANCE", "Success") },
        { "HIEU NANG", ("⚡", "PERFORMANCE", "Success") },
        { "PERFORMANCE", ("⚡", "PERFORMANCE", "Success") },

        // ===== STATUS / CONDITION =====
        { "TÌNH TRẠNG NHIỆT", ("🌡", "THERMAL STATUS", "Info") },
        { "TINH TRANG NHIET", ("🌡", "THERMAL STATUS", "Info") },
        { "THERMAL STATUS", ("🌡", "THERMAL STATUS", "Info") },
        { "TÌNH TRẠNG", ("✓", "STATUS", "Success") },
        { "TINH TRANG", ("✓", "STATUS", "Success") },
        { "STATUS", ("✓", "STATUS", "Success") },

        // ===== HEALTH =====
        { "SỨC KHỎE", ("♥", "HEALTH", "Success") },
        { "SUC KHOE", ("♥", "HEALTH", "Success") },
        { "HEALTH", ("♥", "HEALTH", "Success") },

        // ===== SUITABLE FOR / USE CASES =====
        { "MỤC ĐÍCH SỬ DỤNG", ("🎯", "USE CASES", "Info") },
        { "MUC DICH SU DUNG", ("🎯", "USE CASES", "Info") },
        { "USE CASES", ("🎯", "USE CASES", "Info") },
        { "CÔNG VIỆC PHÙ HỢP", ("🎯", "SUITABLE FOR", "Success") },
        { "CONG VIEC PHU HOP", ("🎯", "SUITABLE FOR", "Success") },
        { "SUITABLE FOR", ("🎯", "SUITABLE FOR", "Success") },
        { "SUITABLE WORKLOADS", ("🎯", "SUITABLE WORKLOADS", "Success") },
        { "PHÙ HỢP CHO", ("🎯", "SUITABLE FOR", "Info") },
        { "PHU HOP CHO", ("🎯", "SUITABLE FOR", "Info") },

        // ===== PROS / STRENGTHS =====
        { "ƯU ĐIỂM CHI TIẾT", ("✓", "DETAILED PROS", "Success") },
        { "UU DIEM CHI TIET", ("✓", "DETAILED PROS", "Success") },
        { "DETAILED PROS", ("✓", "DETAILED PROS", "Success") },
        { "ƯU ĐIỂM", ("✓", "PROS", "Success") },
        { "UU DIEM", ("✓", "PROS", "Success") },
        { "PROS", ("✓", "PROS", "Success") },
        { "ĐIỂM MẠNH", ("✓", "STRENGTHS", "Success") },
        { "DIEM MANH", ("✓", "STRENGTHS", "Success") },
        { "STRENGTHS", ("✓", "STRENGTHS", "Success") },

        // ===== WARNINGS / LIMITATIONS =====
        { "HẠN CHẾ & CẢNH BÁO", ("⚠", "LIMITATIONS & WARNINGS", "Warning") },
        { "HAN CHE & CANH BAO", ("⚠", "LIMITATIONS & WARNINGS", "Warning") },
        { "HẠN CHẾ & LƯU Ý", ("⚠", "LIMITATIONS & NOTES", "Warning") },
        { "HAN CHE & LUU Y", ("⚠", "LIMITATIONS & NOTES", "Warning") },
        { "LIMITATIONS & NOTES", ("⚠", "LIMITATIONS & NOTES", "Warning") },
        { "HẠN CHẾ", ("⚠", "LIMITATIONS", "Warning") },
        { "HAN CHE", ("⚠", "LIMITATIONS", "Warning") },
        { "LIMITATIONS", ("⚠", "LIMITATIONS", "Warning") },
        { "CẢNH BÁO", ("⚠", "WARNINGS", "Warning") },
        { "CANH BAO", ("⚠", "WARNINGS", "Warning") },
        { "WARNINGS", ("⚠", "WARNINGS", "Warning") },
        { "LƯU Ý KHI CHƠI GAME", ("⚠", "GAMING NOTES", "Warning") },
        { "LUU Y KHI CHOI GAME", ("⚠", "GAMING NOTES", "Warning") },
        { "GAMING TIPS", ("⚠", "GAMING TIPS", "Warning") },
        { "LƯU Ý", ("⚠", "NOTES", "Warning") },
        { "LUU Y", ("⚠", "NOTES", "Warning") },
        { "NOTES", ("⚠", "NOTES", "Warning") },

        // ===== RECOMMENDATION / ADVICE =====
        { "LỜI KHUYÊN ĐẦU TƯ", ("💡", "INVESTMENT ADVICE", "Info") },
        { "LOI KHUYEN DAU TU", ("💡", "INVESTMENT ADVICE", "Info") },
        { "INVESTMENT ADVICE", ("💡", "INVESTMENT ADVICE", "Info") },
        { "TƯ VẤN MUA SẮM", ("💡", "BUYING ADVICE", "Success") },
        { "TU VAN MUA SAM", ("💡", "BUYING ADVICE", "Success") },
        { "BUYING ADVICE", ("💡", "BUYING ADVICE", "Success") },
        { "KHUYẾN NGHỊ MUA", ("💡", "BUY RECOMMENDATION", "Success") },
        { "KHUYEN NGHI MUA", ("💡", "BUY RECOMMENDATION", "Success") },
        { "KHUYẾN NGHỊ", ("💡", "RECOMMENDATION", "Success") },
        { "KHUYEN NGHI", ("💡", "RECOMMENDATION", "Success") },
        { "USAGE RECOMMENDATIONS", ("💡", "USAGE RECOMMENDATIONS", "Info") },
        { "RECOMMENDATIONS", ("💡", "RECOMMENDATIONS", "Success") },
        { "RECOMMENDATION", ("💡", "RECOMMENDATION", "Success") },
        { "LỜI KHUYÊN", ("💡", "ADVICE", "Success") },
        { "LOI KHUYEN", ("💡", "ADVICE", "Success") },
        { "ADVICE", ("💡", "ADVICE", "Success") },
        { "KẾT LUẬN", ("💡", "CONCLUSION", "Success") },
        { "KET LUAN", ("💡", "CONCLUSION", "Success") },
        { "CONCLUSION", ("💡", "CONCLUSION", "Success") },

        // ===== UPGRADE =====
        { "NÂNG CẤP ĐỀ XUẤT", ("▲", "SUGGESTED UPGRADES", "Info") },
        { "NANG CAP DE XUAT", ("▲", "SUGGESTED UPGRADES", "Info") },
        { "NÂNG CẤP", ("▲", "UPGRADE", "Info") },
        { "NANG CAP", ("▲", "UPGRADE", "Info") },
        { "UPGRADE", ("▲", "UPGRADE", "Info") },
        { "SUGGESTED UPGRADES", ("▲", "SUGGESTED UPGRADES", "Info") },
        { "UPGRADE SUGGESTIONS", ("▲", "UPGRADE SUGGESTIONS", "Info") },

        // ===== GAMING / CAPABILITY =====
        { "KHẢ NĂNG GAMING", ("🎮", "GAMING CAPABILITY", "Info") },
        { "KHA NANG GAMING", ("🎮", "GAMING CAPABILITY", "Info") },
        { "CAPABILITY", ("🎮", "CAPABILITY", "Info") },
        { "GAME PHÙ HỢP", ("🎮", "COMPATIBLE GAMES", "Success") },
        { "GAME PHU HOP", ("🎮", "COMPATIBLE GAMES", "Success") },
        { "SUITABLE GAMES", ("🎮", "SUITABLE GAMES", "Success") },
        { "GAME KHÔNG PHÙ HỢP", ("✕", "INCOMPATIBLE GAMES", "Warning") },
        { "GAME KHONG PHU HOP", ("✕", "INCOMPATIBLE GAMES", "Warning") },
        { "UNSUITABLE GAMES", ("✕", "UNSUITABLE GAMES", "Warning") },
        { "GAMING", ("🎮", "GAMING", "Info") },

        // ===== CREATIVE WORK =====
        { "CÔNG VIỆC SÁNG TẠO", ("🎨", "CREATIVE WORK", "Info") },
        { "CONG VIEC SANG TAO", ("🎨", "CREATIVE WORK", "Info") },
        { "CREATIVE WORK", ("🎨", "CREATIVE WORK", "Info") },

        // ===== PRICE / VALUE =====
        { "CHI PHÍ ƯỚC TÍNH", ("💰", "ESTIMATED COST", "Info") },
        { "CHI PHI UOC TINH", ("💰", "ESTIMATED COST", "Info") },
        { "GIÁ TRỊ ƯỚC TÍNH", ("💰", "ESTIMATED VALUE", "Info") },
        { "GIA TRI UOC TINH", ("💰", "ESTIMATED VALUE", "Info") },
        { "ESTIMATED VALUE", ("💰", "ESTIMATED VALUE", "Info") },
        { "CHI PHÍ THAY PIN", ("💰", "BATTERY REPLACEMENT COST", "Warning") },
        { "CHI PHI THAY PIN", ("💰", "BATTERY REPLACEMENT COST", "Warning") },
        { "GIÁ HỢP LÝ", ("💰", "FAIR PRICE", "Info") },
        { "GIA HOP LY", ("💰", "FAIR PRICE", "Info") },

        // ===== BATTERY-SPECIFIC =====
        { "TUỔI THỌ CÒN LẠI", ("⏳", "REMAINING LIFESPAN", "Info") },
        { "TUOI THO CON LAI", ("⏳", "REMAINING LIFESPAN", "Info") },
        { "REMAINING LIFESPAN", ("⏳", "REMAINING LIFESPAN", "Info") },
        { "THỜI LƯỢNG SỬ DỤNG", ("⏳", "USAGE TIME", "Info") },
        { "THOI LUONG SU DUNG", ("⏳", "USAGE TIME", "Info") },

        // ===== TEMPERATURE-SPECIFIC =====
        { "HỆ THỐNG TẢN NHIỆT", ("🌡", "COOLING SYSTEM", "Info") },
        { "HE THONG TAN NHIET", ("🌡", "COOLING SYSTEM", "Info") },
        { "COOLING SYSTEM", ("🌡", "COOLING SYSTEM", "Info") },

        // ===== HARDWARE COMPONENTS =====
        { "CPU", ("⚙", "CPU", "Success") },
        { "GPU", ("🖥", "GPU", "Warning") },
        { "RAM", ("▤", "RAM", "Success") },
        { "SSD", ("💾", "SSD", "Info") },
        { "NHIỆT ĐỘ", ("🌡", "TEMPERATURE", "Info") },
        { "NHIET DO", ("🌡", "TEMPERATURE", "Info") },
        { "TEMPERATURE", ("🌡", "TEMPERATURE", "Info") },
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
