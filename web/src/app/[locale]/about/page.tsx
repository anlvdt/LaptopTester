import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { ArrowRight, BadgeCheck, ClipboardCheck, Eye, HeartHandshake, Laptop, ShieldCheck } from "lucide-react";
import { Link } from "@/i18n/navigation";
import { Badge, Card } from "@/components/shared/ui-primitives";
import { HomeBreadcrumb } from "@/components/shared/HomeBreadcrumb";

const AUDIENCES = {
  vi: [
    "Người cần kiểm tra laptop ngay trên trình duyệt trước khi tin kết quả.",
    "Người muốn báo cáo rõ: mục nào quan sát được, mục nào trình duyệt không đọc.",
  ],
  en: [
    "Anyone who needs to check a laptop in the browser before trusting the result.",
    "Anyone who wants a report that labels what the browser can and cannot read.",
  ],
} as const;

const PRINCIPLES = {
  vi: [
    {
      title: "Nói đúng mức bằng chứng",
      desc: "Kết quả được tách rõ thành người dùng xác nhận, trình duyệt quan sát được, ước tính, hoặc không khả dụng trong trình duyệt.",
    },
    {
      title: "Không cần cài đặt để bắt đầu",
      desc: "Các bài kiểm tra chính chạy trên web. Với phần cần OS tool, LaptopTester Web chỉ hướng dẫn bạn đối chiếu thủ công.",
    },
    {
      title: "Riêng tư trước",
      desc: "Camera và micro xử lý tại máy trong phiên kiểm tra. Báo cáo tạm lưu trong trình duyệt, không yêu cầu tài khoản.",
    },
  ],
  en: [
    {
      title: "Evidence is labeled",
      desc: "Results are separated into user-confirmed, browser-observed, estimated, or unavailable in the browser.",
    },
    {
      title: "No install to begin",
      desc: "Core checks run on the web. For OS-level evidence, LaptopTester Web guides you to cross-check manually.",
    },
    {
      title: "Privacy first",
      desc: "Camera and microphone data stay local during the test. Reports are temporary browser data and require no account.",
    },
  ],
} as const;

const HUB_FLOWS = {
  vi: [
    { label: "Kiểm tra nhanh", href: "/test/quick", desc: "Chạy 8 mục trong khoảng 2–3 phút rồi xem báo cáo." },
    { label: "Từng mục", href: "/test", desc: "Làm kỹ hơn một cái: màn hình, phím, touchpad, camera, micro, loa, pin, mạng." },
    { label: "Báo cáo", href: "/report", desc: "Tóm tắt phiên: đạt, cảnh báo, chưa chạy — và giới hạn trình duyệt." },
  ],
  en: [
    { label: "Quick check", href: "/test/quick", desc: "Run all 8 items in about 2–3 minutes, then read the report." },
    { label: "One item at a time", href: "/test", desc: "Look closer at display, keyboard, touchpad, camera, mic, speakers, battery, or network." },
    { label: "Report", href: "/report", desc: "Session summary: pass, warn, untested — plus browser limits." },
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
    title: vi ? "Giới thiệu LaptopTester Web" : "About LaptopTester Web",
    description: vi
      ? "LaptopTester Web là công cụ kiểm tra laptop trên trình duyệt: 8 mục, báo cáo, ghi rõ giới hạn."
      : "LaptopTester Web is a browser laptop check: 8 items, a report, and labeled limits.",
  };
}

export default async function AboutPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const lang = locale === "en" ? "en" : "vi";
  const vi = lang === "vi";
  const t = await getTranslations({ locale, namespace: "staticPages.about" });

  return (
    <main className="bg-background text-foreground">
      <div className="mx-auto max-w-6xl px-5 py-8 sm:px-8 sm:py-10">
        <HomeBreadcrumb current={t("title")} />

        <section className="grid gap-6 lg:grid-cols-[1.15fr_0.85fr] lg:items-stretch">
          <div className="rounded-[8px] border border-border bg-card p-6 sm:p-8">
            <Badge tone="brand" size="sm">
              {vi ? "Giới thiệu" : "About"}
            </Badge>
            <h1 className="mt-4 max-w-3xl text-2xl font-bold leading-tight tracking-tight sm:text-page">
              {vi ? "LaptopTester Web là công cụ kiểm tra laptop thực dụng" : "LaptopTester Web is a practical laptop screening tool"}
            </h1>
            <p className="mt-5 max-w-3xl text-body leading-relaxed text-muted-foreground">
              {vi
                ? "LaptopTester Web giúp bạn sàng lọc laptop ngay trên trình duyệt, ghi rõ điều gì quan sát được, điều gì chỉ là ước tính, và điều gì cần đối chiếu thêm bằng hệ điều hành hoặc công cụ chuyên dụng."
                : "LaptopTester Web helps you screen a laptop in the browser while clearly labeling what is observed, what is estimated, and what still needs OS-level or specialist confirmation."}
            </p>
            <div className="mt-6 flex flex-wrap gap-3">
              <Link
                href="/guide"
                className="inline-flex h-11 items-center justify-center gap-2 rounded-lg bg-foreground px-4 text-body font-semibold text-background transition-opacity hover:opacity-90"
              >
                {vi ? "Xem hướng dẫn sử dụng" : "Read the user guide"}
                <ArrowRight className="h-4 w-4" />
              </Link>
              <Link
                href="/test/quick"
                className="inline-flex h-11 items-center justify-center gap-2 rounded-lg border border-border bg-background px-4 text-body font-semibold text-foreground transition-colors hover:bg-muted/50"
              >
                {vi ? "Bắt đầu kiểm tra" : "Start checking"}
              </Link>
            </div>
          </div>

          <Card className="flex h-full flex-col rounded-lg p-6">
            <div className="flex items-center gap-3">
              <div className="flex h-11 w-11 items-center justify-center rounded-md bg-foreground text-background">
                <Laptop className="h-5 w-5" />
              </div>
              <div>
                <h2 className="font-bold">{vi ? "Dành cho ai?" : "Who is it for?"}</h2>
                <p className="text-meta text-muted-foreground">{vi ? "Các tình huống dùng laptop ngoài đời thật." : "Real-world laptop moments."}</p>
              </div>
            </div>
            <ul className="mt-5 space-y-3 text-meta leading-relaxed text-muted-foreground">
              {AUDIENCES[lang].map((item) => (
                <li key={item} className="flex gap-3">
                  <BadgeCheck className="mt-0.5 h-4 w-4 shrink-0 text-emerald-600" />
                  <span>{item}</span>
                </li>
              ))}
            </ul>
          </Card>
        </section>

        <section className="mt-8 grid gap-4 md:grid-cols-3">
          {PRINCIPLES[lang].map((item, index) => {
            const Icon = [Eye, ShieldCheck, HeartHandshake][index];
            return (
              <Card key={item.title} className="rounded-[8px] p-5">
                <Icon className="h-5 w-5 text-brand-600" />
                <h2 className="mt-4 text-body font-bold">{item.title}</h2>
                <p className="mt-2 text-meta leading-relaxed text-muted-foreground">{item.desc}</p>
              </Card>
            );
          })}
        </section>

        <section className="mt-8 rounded-[8px] border border-border bg-card p-6 sm:p-8">
          <div className="max-w-3xl">
            <div className="text-caption font-bold uppercase tracking-[0.2em] text-muted-foreground">
              {vi ? "LAPTOPTESTER WEB LÀM GÌ" : "WHAT LAPTOPTESTER WEB DOES"}
            </div>
            <h2 className="mt-3 text-title font-bold tracking-tight">
              {vi ? "Ba cửa vào việc kiểm tra" : "Three ways into the checks"}
            </h2>
            <p className="mt-3 text-meta leading-relaxed text-muted-foreground">
              {vi
                ? "LaptopTester Web không cố biến trình duyệt thành phòng lab. Thay vào đó, ứng dụng gom các bước người dùng thường phải tự làm rời rạc thành một quy trình có nhãn bằng chứng rõ ràng."
                : "LaptopTester Web does not pretend the browser is a lab. It gathers the steps people already do manually into a clearer flow with explicit evidence labels."}
            </p>
          </div>
          <div className="mt-6 grid gap-3 lg:grid-cols-3">
            {HUB_FLOWS[lang].map((flow) => (
              <Link
                key={flow.href}
                href={flow.href}
                className="group rounded-[8px] border border-border bg-background p-4 transition-colors hover:border-brand-600/40 hover:bg-muted/30"
              >
                <ClipboardCheck className="h-4 w-4 text-brand-600" />
                <h3 className="mt-3 text-body font-semibold">{flow.label}</h3>
                <p className="mt-2 text-meta leading-relaxed text-muted-foreground">{flow.desc}</p>
                <span className="mt-3 inline-flex items-center gap-1 text-caption font-semibold text-foreground">
                  {vi ? "Mở" : "Open"}
                  <ArrowRight className="h-3.5 w-3.5 transition-transform group-hover:translate-x-0.5" />
                </span>
              </Link>
            ))}
          </div>
        </section>

        <section className="mt-8 grid gap-4 lg:grid-cols-2">
          <Card className="rounded-[8px] p-6">
            <h2 className="text-body font-bold">{vi ? "Giới hạn cần biết" : "Important limits"}</h2>
            <p className="mt-3 text-meta leading-relaxed text-muted-foreground">
              {vi
                ? "Trình duyệt không đọc được sức khỏe pin, chu kỳ sạc, dung lượng thiết kế, tuổi SSD, nhiệt độ chuẩn, SPL loa, lỗi pixel vật lý hay chất lượng mạng kiểu phòng lab. Những mục đó được ghi là không khả dụng hoặc cần đối chiếu bằng OS tool."
                : "The browser cannot read battery health, cycle count, design capacity, SSD wear, calibrated thermals, speaker SPL, physical pixel defects, or lab-grade network quality. Those items are labeled unavailable or require OS-level cross-checks."}
            </p>
          </Card>
          <Card className="rounded-[8px] p-6">
            <h2 className="text-body font-bold">{vi ? "Dùng đúng mục đích" : "Use it for the right purpose"}</h2>
            <p className="mt-3 text-meta leading-relaxed text-muted-foreground">
              {vi
                ? "Dùng kết quả để biết mục nào cần xem lại. Không xem điểm tổng như chứng nhận hay bảo hành tình trạng máy."
                : "Use the result to see which items need another look. Do not treat the overall score as certification or a condition warranty."}
            </p>
          </Card>
        </section>
      </div>
    </main>
  );
}
