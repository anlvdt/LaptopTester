import type { Metadata } from "next";
import {
  ArrowRight,
  Battery,
  Camera,
  CheckCircle2,
  ClipboardCheck,
  FileText,
  Keyboard,
  Mic,
  Monitor,
  ShieldAlert,
  Volume2,
  Wifi,
} from "lucide-react";
import { Link } from "@/i18n/navigation";
import { Badge, Card } from "@/components/shared/ui-primitives";
import { HomeBreadcrumb } from "@/components/shared/HomeBreadcrumb";
import Script from "next/script";
import {
  breadcrumbSchema,
  faqSchema,
} from "@/lib/seo/structuredData";

/** Guide page FAQ candidates for JSON-LD (mirrors the guide's own advice). */
const guideFaqItems: Record<"vi" | "en", { question: string; answer: string }[]> = {
  vi: [
    {
      question: "Báo cáo của LaptopTester Web có giá trị pháp lý để bàn giao máy không?",
      answer:
        "Báo cáo là căn cứ thực tế do người dùng tự xác nhận từng hạng mục, hữu ích để người mua và người bán thống nhất tình trạng máy trước khi giao dịch. Nó không thay thế biên bản kiểm định chuyên nghiệp; với giao dịch giá trị lớn nên kết hợp công cụ OS (ví dụ đọc chu kỳ pin) hoặc kiểm định bên thứ ba.",
    },
    {
      question: "Tại sao kiểm tra pin chỉ hiển thị mức pin và trạng thái sạc?",
      answer:
        "Trình duyệt hiện chỉ cho phép đọc mức pin và trạng thái sạc; sức khỏe pin, chu kỳ sạc và công suất thiết kế cần công cụ của hệ điều hành (pinreport trên Windows, Cycle Count trên macOS) hoặc BIOS. LaptopTester Web hướng dẫn cách đối chiếu bổ sung trong phần kiểm tra pin.",
    },
    {
      question: "Kết quả tốc độ mạng có chính xác như các app speedtest không?",
      answer:
        "Kết quả là ước lượng HTTP tại thời điểm đo, chịu ảnh hưởng của Wi-Fi, máy chủ đích, VPN và tải nền. Nó phù hợp để so sánh tương đối (máy này mạng ổn hơn máy kia) chứ không phải chuẩn phòng lab; nếu cần con số chuẩn nên dùng speedtest chính thức.",
    },
  ],
  en: [
    {
      question: "Is the LaptopTester Web report legally valid for a handover?",
      answer:
        "The report is a factual record based on the user's own confirmations per check, useful for buyer and seller to agree on the machine's condition before the transaction. It does not replace a professional inspection; for high-value deals, combine it with OS tools (e.g., battery cycle count) or a third-party inspection.",
    },
    {
      question: "Why does the battery check only show level and charging state?",
      answer:
        "Browsers currently expose only charge level and status; battery health and cycle count require OS tools (Battery Report on Windows, Cycle Count on macOS) or BIOS. LaptopTester Web explains how to cross-check in the battery section.",
    },
    {
      question: "How accurate is the network speed result compared to speedtest apps?",
      answer:
        "It is an HTTP estimate at the time of testing, affected by Wi-Fi, the target server, VPNs, and background load. It suits relative comparison between machines rather than lab-grade measurement; use an official speedtest if you need certified numbers.",
    },
  ],
};

const QUICK_STEPS = {
  vi: [
    "Sạc máy hoặc cắm nguồn, đóng bớt tab nặng, tăng sáng màn hình về mức dễ nhìn.",
    "Mở Kiểm tra nhanh và đi theo 8 bước: màn hình, bàn phím, touchpad, camera, micro, loa, pin, mạng.",
    "Với bước cần quan sát bằng mắt hoặc tai, tự xác nhận trung thực thay vì bấm đạt cho nhanh.",
    "Xem báo cáo cuối phiên và ghi lại hạng mục cảnh báo. Pin sức khỏe và SMART ổ cần công cụ hệ điều hành.",
  ],
  en: [
    "Charge the laptop or plug it in, close heavy tabs, and set display brightness to a comfortable level.",
    "Open Quick Test and follow the 8 steps: display, keyboard, touchpad, camera, mic, speakers, battery, and network.",
    "For visual or audio checks, confirm honestly instead of marking a step as passed too quickly.",
    "Review the session report and note warnings. Battery health and drive SMART need OS tools.",
  ],
} as const;

const DETAILED_TESTS = {
  vi: [
    { icon: Monitor, name: "Màn hình", href: "/test/display", tip: "Dùng nền màu, trắng/đen và pattern để tìm điểm chết, hở sáng, bóng mờ; LaptopTester Web không chứng nhận lỗi pixel vật lý." },
    { icon: Keyboard, name: "Bàn phím", href: "/test/keyboard", tip: "Chọn layout gần đúng, nhấn từng phím thực tế; kiểm tra thêm phím Fn/đèn nền bằng OS hoặc firmware nếu cần." },
    { icon: Camera, name: "Camera", href: "/test/camera", tip: "Cấp quyền khi được hỏi, kiểm tra preview, độ phân giải trình duyệt đọc được và tự nhận xét chất lượng hình." },
    { icon: Mic, name: "Micro", href: "/test/microphone", tip: "Giữ yên vài giây để lấy nền nhiễu, sau đó nói bình thường; chỉ coi SNR là ước lượng trong môi trường hiện tại." },
    { icon: Volume2, name: "Loa", href: "/test/speaker", tip: "Nghe trái/phải, âm lượng và méo tiếng bằng tai; trình duyệt không đo SPL chuẩn phòng lab." },
    { icon: Battery, name: "Pin", href: "/test/battery", tip: "Trình duyệt thường chỉ thấy mức pin/trạng thái sạc; sức khỏe pin và chu kỳ sạc cần OS tool hoặc BIOS." },
    { icon: Wifi, name: "Mạng", href: "/test/network", tip: "Kết quả là ước lượng HTTP tại thời điểm đo, chịu ảnh hưởng Wi-Fi, server, VPN và tải nền." },
  ],
  en: [
    { icon: Monitor, name: "Display", href: "/test/display", tip: "Use color, black/white, and pattern screens to look for dead pixels, bleed, and ghosting; LaptopTester Web does not certify physical pixel defects." },
    { icon: Keyboard, name: "Keyboard", href: "/test/keyboard", tip: "Pick the closest layout and press each physical key; verify Fn keys or backlight in the OS/firmware if needed." },
    { icon: Camera, name: "Camera", href: "/test/camera", tip: "Grant permission when prompted, inspect the preview, browser-readable resolution, and your own image-quality observation." },
    { icon: Mic, name: "Microphone", href: "/test/microphone", tip: "Stay quiet briefly for the noise baseline, then speak normally; treat SNR as an estimate for this environment." },
    { icon: Volume2, name: "Speakers", href: "/test/speaker", tip: "Listen for left/right channels, loudness, and distortion; the browser cannot measure lab-grade SPL." },
    { icon: Battery, name: "Battery", href: "/test/battery", tip: "Browsers usually expose only charge level/status; health and cycle count require OS tools or BIOS." },
    { icon: Wifi, name: "Network", href: "/test/network", tip: "Results are HTTP estimates at the time of testing and can be affected by Wi-Fi, servers, VPNs, and background traffic." },
  ],
} as const;

const WORKFLOWS = {
  vi: [
    {
      title: "Kiểm tra nhanh",
      href: "/test/quick",
      cta: "Bắt đầu kiểm tra",
      steps: [
        "Mở kiểm tra nhanh và làm 8 mục lần lượt.",
        "Trả lời đúng những gì bạn thấy, nghe, hoặc bấm được.",
        "Xem báo cáo: đạt, cảnh báo, chưa chạy.",
        "Pin sức khỏe và SMART ổ không có trong trình duyệt — dùng công cụ hệ điều hành nếu cần.",
      ],
    },
    {
      title: "Từng mục",
      href: "/test",
      cta: "Xem từng mục",
      steps: [
        "Chọn một mục khi đã nghi vấn.",
        "Làm đủ thao tác trên trang đó.",
        "Quay lại báo cáo để xem mục đó đổi trạng thái.",
        "Không cần làm hết 8 mục nếu chỉ muốn kiểm một cái.",
      ],
    },
  ],
  en: [
    {
      title: "Quick check",
      href: "/test/quick",
      cta: "Start checking",
      steps: [
        "Open the quick check and go through all 8 items.",
        "Answer what you actually see, hear, or can press.",
        "Read the report: pass, warn, or not run.",
        "Battery health and drive SMART are not in the browser — use OS tools if you need them.",
      ],
    },
    {
      title: "One item at a time",
      href: "/test",
      cta: "See each item",
      steps: [
        "Pick one item when you already suspect a problem.",
        "Finish the steps on that page.",
        "Return to the report to see the updated status.",
        "You do not need all 8 items if you only care about one.",
      ],
    },
  ],
} as const;

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  const vi = locale !== "en";
  return {
    title: vi ? "Hướng dẫn sử dụng LaptopTester Web" : "LaptopTester Web User Guide",
    description: vi
      ? "Hướng dẫn dùng LaptopTester Web: kiểm tra nhanh, từng mục, và đọc báo cáo."
      : "A guide to LaptopTester Web: the quick check, one item at a time, and the report.",
  };
}

export default async function GuidePage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const lang = locale === "en" ? "en" : "vi";
  const vi = lang === "vi";

  return (
    <main className="bg-background text-foreground">
      <div className="mx-auto max-w-6xl px-5 py-8 sm:px-8 sm:py-10">
        <Script
          id="guide-breadcrumb-jsonld"
          type="application/ld+json"
          dangerouslySetInnerHTML={{
            __html: JSON.stringify(breadcrumbSchema(lang, [
              { name: vi ? "Trang chủ" : "Home", path: "" },
              { name: vi ? "Hướng dẫn" : "Guide", path: "/guide" },
            ])),
          }}
        />
        <Script
          id="guide-faq-jsonld"
          type="application/ld+json"
          dangerouslySetInnerHTML={{
            __html: JSON.stringify(faqSchema(guideFaqItems[lang])),
          }}
        />
        <HomeBreadcrumb current={vi ? "Hướng dẫn" : "Guide"} />

        <section className="rounded-[8px] border border-border bg-card p-6 sm:p-8">
          <Badge tone="brand" size="sm">
            {vi ? "Hướng dẫn sử dụng" : "User guide"}
          </Badge>
          <div className="mt-4 grid gap-6 lg:grid-cols-[1fr_0.42fr] lg:items-end">
            <div>
              <h1 className="max-w-3xl text-2xl font-bold leading-tight tracking-tight sm:text-page">
                {vi ? "Dùng LaptopTester Web theo đúng tình huống của bạn" : "Use LaptopTester Web for your exact laptop moment"}
              </h1>
              <p className="mt-4 max-w-3xl text-body leading-relaxed text-muted-foreground">
                {vi
                  ? "Bắt đầu bằng kiểm tra nhanh. Khi nghi một cái, mở từng mục. Đọc nhãn bằng chứng trên báo cáo trước khi kết luận."
                  : "Start with the quick check. If one item looks wrong, open it on its own. Read the evidence labels on the report before concluding."}
              </p>
            </div>
            <Link
              href="/test/quick"
              className="inline-flex h-11 items-center justify-center gap-2 rounded-lg bg-foreground px-4 text-body font-semibold text-background transition-opacity hover:opacity-90"
            >
              {vi ? "Bắt đầu kiểm tra" : "Start checking"}
              <ArrowRight className="h-4 w-4" />
            </Link>
          </div>
        </section>

        <section className="mt-8 grid gap-4 lg:grid-cols-[0.85fr_1.15fr]">
          <Card className="rounded-[8px] p-6">
            <div className="flex items-center gap-3">
              <CheckCircle2 className="h-6 w-6 text-emerald-600" />
              <h2 className="text-body font-bold">{vi ? "Quy trình nhanh 2-3 phút" : "The 2-3 minute quick flow"}</h2>
            </div>
            <ol className="mt-5 space-y-4 text-meta leading-relaxed text-muted-foreground">
              {QUICK_STEPS[lang].map((step, index) => (
                <li key={step} className="flex gap-3">
                  <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-muted text-caption font-bold text-foreground">
                    {index + 1}
                  </span>
                  <span>{step}</span>
                </li>
              ))}
            </ol>
          </Card>

          <Card className="rounded-[8px] p-6">
            <div className="flex items-center gap-3">
              <ShieldAlert className="h-6 w-6 text-amber-600" />
              <h2 className="text-body font-bold">{vi ? "Đọc kết quả như thế nào" : "How to read results"}</h2>
            </div>
            <div className="mt-5 grid gap-3 sm:grid-cols-2">
              {(vi
                ? [
                    ["Người dùng xác nhận", "Bạn quan sát/nghe/nhấn và tự xác nhận kết quả."],
                    ["Trình duyệt quan sát", "API trình duyệt đọc được dữ liệu trong phiên hiện tại."],
                    ["Ước tính", "Kết quả phụ thuộc môi trường, thiết bị mạng hoặc điều kiện đo."],
                    ["Không khả dụng", "Trình duyệt không thể đọc thông tin đó; cần OS tool hoặc kiểm tra ngoài."],
                  ]
                : [
                    ["User-confirmed", "You observe, listen, press, and confirm the result."],
                    ["Browser-observed", "A browser API can read the value during the session."],
                    ["Estimated", "The result depends on environment, network, or measurement conditions."],
                    ["Unavailable", "The browser cannot read it; use OS tools or external checks."],
                  ]).map(([label, desc]) => (
                <div key={label} className="rounded-[8px] border border-border bg-background p-4">
                  <h3 className="text-body font-semibold">{label}</h3>
                  <p className="mt-1 text-meta leading-relaxed text-muted-foreground">{desc}</p>
                </div>
              ))}
            </div>
          </Card>
        </section>

        <section className="mt-8">
          <div className="mb-4 flex items-end justify-between gap-4">
            <div>
              <div className="text-caption font-bold uppercase tracking-[0.2em] text-muted-foreground">
                {vi ? "KIỂM TRA CHI TIẾT" : "DETAILED CHECKS"}
              </div>
              <h2 className="mt-2 text-title font-bold tracking-tight">
                {vi ? "Khi cần đào sâu từng linh kiện" : "When you need to inspect one component"}
              </h2>
            </div>
            <Link href="/test" className="hidden text-body font-semibold text-foreground underline-offset-4 hover:underline sm:inline-flex">
              {vi ? "Xem tất cả" : "View all"}
            </Link>
          </div>
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {DETAILED_TESTS[lang].map((test) => {
              const Icon = test.icon;
              return (
                <Link
                  key={test.href}
                  href={test.href}
                  className="group rounded-[8px] border border-border bg-card p-4 transition-colors hover:border-brand-600/40 hover:bg-muted/20"
                >
                  <Icon className="h-5 w-5 text-brand-600" />
                  <h3 className="mt-3 text-body font-semibold">{test.name}</h3>
                  <p className="mt-2 text-meta leading-relaxed text-muted-foreground">{test.tip}</p>
                  <span className="mt-3 inline-flex items-center gap-1 text-caption font-semibold text-foreground">
                    {vi ? "Mở bài kiểm tra" : "Open check"}
                    <ArrowRight className="h-3.5 w-3.5 transition-transform group-hover:translate-x-0.5" />
                  </span>
                </Link>
              );
            })}
          </div>
        </section>

        <section className="mt-8">
          <div className="mb-4">
            <div className="text-caption font-bold uppercase tracking-[0.2em] text-muted-foreground">
              {vi ? "LUỒNG SỬ DỤNG" : "WORKFLOWS"}
            </div>
            <h2 className="mt-2 text-title font-bold tracking-tight">
              {vi ? "Hướng dẫn theo mục đích" : "Guides by intent"}
            </h2>
          </div>
          <div className="grid gap-4 lg:grid-cols-2">
            {WORKFLOWS[lang].map((workflow, index) => {
              const Icon = [ClipboardCheck, FileText][index];
              return (
                <Card key={workflow.title} className="rounded-[8px] p-5">
                  <div className="flex items-start gap-3">
                    <Icon className="mt-0.5 h-5 w-5 text-brand-600" />
                    <div>
                      <h3 className="text-body font-bold">{workflow.title}</h3>
                      <ol className="mt-3 space-y-2 text-meta leading-relaxed text-muted-foreground">
                        {workflow.steps.map((step, stepIndex) => (
                          <li key={step} className="flex gap-2">
                            <span className="font-bold text-foreground">{stepIndex + 1}.</span>
                            <span>{step}</span>
                          </li>
                        ))}
                      </ol>
                      <Link
                        href={workflow.href}
                        className="mt-4 inline-flex h-10 items-center justify-center gap-2 rounded-lg border border-border bg-background px-3 text-body font-semibold transition-colors hover:bg-muted/50"
                      >
                        {workflow.cta}
                        <ArrowRight className="h-4 w-4" />
                      </Link>
                    </div>
                  </div>
                </Card>
              );
            })}
          </div>
        </section>
      </div>
    </main>
  );
}
