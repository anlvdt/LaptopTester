import { ChevronDown } from "lucide-react";
import { homeFaqItems } from "@/lib/seo/faqContent";

/**
 * Visible FAQ mirror of faqSchema (src/lib/seo/structuredData.ts).
 * Copy lives in homeFaqItems so JSON-LD and on-page text stay identical.
 */
export default function FaqSection({ locale }: { locale: "vi" | "en" }) {
  const items = homeFaqItems[locale];
  const title = locale === "vi" ? "Câu hỏi thường gặp" : "Frequently asked questions";
  const subtitle =
    locale === "vi"
      ? "Trả lời ngắn cho các câu hỏi hay gặp nhất về LaptopTester Web."
      : "Short answers to the most common questions about LaptopTester Web.";

  return (
    <section className="mx-auto mt-12 max-w-3xl px-5 sm:px-8">
      <div className="mb-5 text-center">
        <h2 className="text-title font-bold tracking-tight text-foreground">
          {title}
        </h2>
        <p className="mt-1.5 text-body text-muted-foreground">{subtitle}</p>
      </div>

      <div className="divide-y divide-border rounded-lg border border-border bg-card">
        {items.map((item, i) => (
          <details key={item.question} className="group" {...(i === 0 ? { open: true } : {})}>
            <summary className="flex min-h-11 cursor-pointer select-none list-none items-center justify-between gap-3 px-4 py-3 text-body font-semibold text-foreground hover:bg-muted/40 transition-colors [&::-webkit-details-marker]:hidden">
              <span>{item.question}</span>
              <ChevronDown
                className="h-4 w-4 shrink-0 text-muted-foreground transition-transform group-open:rotate-180"
                strokeWidth={2}
                aria-hidden
              />
            </summary>
            <p className="px-4 pb-4 text-meta leading-relaxed text-muted-foreground">{item.answer}</p>
          </details>
        ))}
      </div>
    </section>
  );
}
