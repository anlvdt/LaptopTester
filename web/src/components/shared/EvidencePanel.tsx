import { Icon } from "@/components/shared/icons";
import { cn } from "@/components/shared/ui-primitives";
import type { HardwareTest } from "@/lib/store/testStore";

type EvidenceTestId = HardwareTest | "quick";
type EvidenceLevel = "E0" | "E1" | "E2" | "E3";

interface EvidencePanelProps {
  testId: EvidenceTestId;
  lang: "vi" | "en";
  className?: string;
  compact?: boolean;
}

interface EvidenceCopy {
  levels: EvidenceLevel[];
  title: string;
  body: string;
  technical: string;
}

export function EvidencePanel({
  testId,
  lang,
  className,
  compact = false,
}: EvidencePanelProps) {
  const copy = getEvidenceCopy(testId, lang);

  return (
    <aside
      className={cn(
        "rounded-lg border border-info-200 bg-info-50 text-info-800 dark:border-info-900/45 dark:bg-info-950/18 dark:text-info-200",
        compact ? "px-3 py-2 text-meta" : "p-4 text-meta",
        className,
      )}
    >
      <div className="flex items-start gap-2.5">
        <Icon.ShieldCheck size={compact ? 14 : 16} className="mt-0.5 shrink-0 text-info-700 dark:text-info-300" />
        <div className="min-w-0">
          <div className="flex flex-wrap items-center gap-1.5">
            {copy.levels.map((level) => (
              <span
                key={level}
                className={cn(
                  "inline-flex min-h-6 items-center rounded px-2 text-caption font-bold",
                  evidenceTone(level),
                )}
              >
                {getPlainEvidenceLabel(level, lang)}
              </span>
            ))}
            <span className="font-bold text-foreground">{copy.title}</span>
          </div>
          <p className={cn("leading-relaxed", compact ? "mt-1" : "mt-1.5")}>{copy.body}</p>
          <details className="mt-2 group">
            <summary className="inline-flex min-h-9 cursor-pointer items-center rounded-md px-2 text-meta font-semibold text-info-800 hover:bg-info-100/70 dark:text-info-300 dark:hover:bg-info-900/35">
              {lang === "vi" ? "Xem chi tiết kỹ thuật" : "View technical details"}
            </summary>
            <div className="mt-2 rounded-md border border-info-200/80 bg-white/55 p-3 dark:border-info-900/55 dark:bg-black/15">
              <div className="flex flex-wrap gap-1.5">
                {copy.levels.map((level) => (
                  <span key={level} className={cn("rounded px-1.5 py-0.5 text-caption font-bold uppercase tracking-[0.08em]", evidenceTone(level))}>
                    {level}
                  </span>
                ))}
              </div>
              <p className="mt-2 text-meta leading-relaxed">{copy.technical}</p>
            </div>
          </details>
        </div>
      </div>
    </aside>
  );
}

function getPlainEvidenceLabel(level: EvidenceLevel, lang: "vi" | "en"): string {
  const vi = lang === "vi";
  if (level === "E0") return vi ? "Web không đọc được" : "Unavailable on the web";
  if (level === "E1") return vi ? "Bạn tự xác nhận" : "You confirm";
  if (level === "E2") return vi ? "Trình duyệt ghi nhận" : "Browser recorded";
  return vi ? "Chỉ là ước lượng" : "Estimate only";
}

function evidenceTone(level: EvidenceLevel): string {
  if (level === "E0") return "bg-zinc-200 text-zinc-700 dark:bg-zinc-800 dark:text-zinc-300";
  if (level === "E1") return "bg-info-100 text-info-800 dark:bg-info-950/45 dark:text-info-300";
  if (level === "E2") return "bg-emerald-100 text-emerald-800 dark:bg-emerald-950/40 dark:text-emerald-300";
  return "bg-amber-100 text-amber-900 dark:bg-amber-950/45 dark:text-amber-300";
}

function getEvidenceCopy(testId: EvidenceTestId, lang: "vi" | "en"): EvidenceCopy {
  const vi = lang === "vi";

  switch (testId) {
    case "quick":
      return {
        levels: ["E1", "E2", "E3"],
        title: vi ? "Kết quả đến từ nhiều nguồn" : "Results use several sources",
        body: vi
          ? "Kết quả gồm thao tác bạn xác nhận và dữ liệu trang web ghi nhận. Mục chưa chạy không được tính là đạt."
          : "Results combine what you confirm with data recorded by the website. Items you did not run are not counted as passes.",
        technical: vi
          ? "E1 là người dùng xác nhận, E2 là dữ liệu Web API/sự kiện trình duyệt, E3 là giá trị ước lượng."
          : "E1 is user confirmation, E2 is Web API/browser-event data, and E3 is an estimate.",
      };
    case "display":
      return {
        levels: ["E1"],
        title: vi ? "Người dùng quan sát" : "User observed",
        body: vi
          ? "Bạn nhìn các mẫu màu và tự xác nhận có chấm bất thường, vùng sáng loang hoặc màu chuyển không mượt hay không."
          : "You inspect the color patterns and confirm whether you see unusual dots, edge glow, or uneven color transitions.",
        technical: vi
          ? "E1: mẫu màu/gradient hỗ trợ quan sát; trình duyệt không quét được điểm chết vật lý nếu không có camera hoặc thiết bị đo ngoài."
          : "E1: color and gradient patterns support visual inspection; the browser cannot scan physical dead pixels without an external camera or instrument.",
      };
    case "keyboard":
      return {
        levels: ["E2", "E3"],
        title: vi ? "Trang web ghi nhận phím bạn bấm" : "The website records your key presses",
        body: vi
          ? "LaptopTester Web chỉ cảnh báo dấu hiệu phím bị giữ lâu hoặc bấm lặp. Một lần không ghi nhận chưa chắc phím đã hỏng."
          : "LaptopTester Web flags signs of long holds or repeated presses. One missed event does not necessarily mean a broken key.",
        technical: vi
          ? "E2/E3: ghi nhận KeyboardEvent.code, keydown/keyup và thời lượng giữ; phím tắt hệ điều hành/trình duyệt có thể không kiểm tra đủ."
          : "E2/E3: records KeyboardEvent.code, keydown/keyup, and hold duration; OS/browser shortcuts may remain partially untestable.",
      };
    case "touchpad":
      return {
        levels: ["E2", "E1"],
        title: vi ? "Thao tác con trỏ + xác nhận của bạn" : "Pointer actions + your confirmation",
        body: vi
          ? "Trang web ghi nhận rê, nhấp và cuộn. Bạn cần xác nhận mình đang dùng bàn rê tích hợp chứ không phải chuột rời."
          : "The website records movement, clicks, and scrolling. You need to confirm that you used the built-in touchpad rather than an external mouse.",
        technical: vi
          ? "E2/E1: pointer và wheel events không tự chứng minh thiết bị nhập là touchpad tích hợp."
          : "E2/E1: pointer and wheel events cannot prove that the input came from the built-in touchpad.",
      };
    case "camera":
      return {
        levels: ["E2", "E1"],
        title: vi ? "Camera hoạt động + bạn xem chất lượng hình" : "Camera activity + your visual check",
        body: vi
          ? "Trang web kiểm tra camera có gửi hình ổn định hay không; bạn là người xác nhận hình có rõ, đúng màu và sạch hay không."
          : "The website checks whether the camera delivers stable video; you confirm whether the image is clear, correctly colored, and clean.",
        technical: vi
          ? "E2/E1: trình duyệt đọc stream settings và khung hình; độ nét, màu và bụi ống kính là quan sát của người dùng."
          : "E2/E1: the browser reads stream settings and delivered frames; sharpness, color, and lens dust remain user-observed.",
      };
    case "microphone":
      return {
        levels: ["E2", "E3"],
        title: vi ? "Có tín hiệu micro + ước lượng độ rõ" : "Microphone signal + clarity estimate",
        body: vi
          ? "Trang web ghi nhận micro có bắt được giọng và có dấu hiệu quá nhỏ hoặc vỡ tiếng hay không. Đây không phải phép đo phòng lab."
          : "The website records whether the microphone detects speech and shows signs of being too quiet or clipped. This is not a lab measurement.",
        technical: vi
          ? "E2/E3: dBFS, clipping và SNR là số đo âm thanh số tương đối, không phải SPL hay đáp tuyến đã hiệu chuẩn."
          : "E2/E3: dBFS, clipping, and SNR are relative digital-audio readings, not calibrated SPL or frequency response.",
      };
    case "speaker":
      return {
        levels: ["E1"],
        title: vi ? "Người dùng nghe và xác nhận" : "User heard and confirmed",
        body: vi
          ? "Trang web phát âm thanh trái/phải và vài cao độ; bạn xác nhận tiếng có đúng bên, đủ rõ và không rè."
          : "The website plays left/right sounds and several pitches; you confirm that they come from the correct side and sound clear.",
        technical: vi
          ? "E1: trình duyệt phát tone nhưng không đo được SPL, độ méo hoặc đáp tuyến nếu không có micro đã hiệu chuẩn."
          : "E1: the browser plays tones but cannot measure SPL, distortion, or response without a calibrated microphone.",
      };
    case "battery":
      return {
        levels: ["E2", "E0"],
        title: vi ? "Chỉ đọc được mức pin và trạng thái sạc" : "Only charge level and charging state are available",
        body: vi
          ? "Trang web không thể tự biết pin còn tốt bao nhiêu, đã sạc bao nhiêu lần hoặc có bị phồng hay không."
          : "The website cannot determine remaining battery health, charge-cycle count, or whether the battery is swollen.",
        technical: vi
          ? "E2/E0: Battery Status API chỉ cung cấp mức pin/trạng thái sạc; sức khỏe pin, cycle count và dung lượng thiết kế cần báo cáo hệ điều hành."
          : "E2/E0: the Battery Status API only exposes level and charging state; health, cycle count, and design capacity require an OS report.",
      };
    case "network":
      return {
        levels: ["E3"],
        title: vi ? "Ước lượng chất lượng kết nối" : "Connection-quality estimate",
        body: vi
          ? "Kết quả cho biết kết nối web lúc kiểm tra có phản hồi và tải dữ liệu nhanh hay chậm. Tốc độ có thể thay đổi theo thời điểm."
          : "The result shows whether the web connection responded and downloaded data quickly or slowly at the time of the check.",
        technical: vi
          ? "E3: đo request HTTP trong trình duyệt; không phải ICMP ping, RFC 3393 jitter hay RFC 6349 throughput."
          : "E3: measured with browser HTTP requests; not ICMP ping, RFC 3393 jitter, or RFC 6349 throughput.",
      };
  }
}
