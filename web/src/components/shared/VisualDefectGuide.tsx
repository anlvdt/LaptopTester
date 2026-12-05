import { Icon } from "@/components/shared/icons";
import Image from "next/image";

export function VisualDefectGuide({ lang }: { lang: "vi" | "en" }) {
  const vi = lang === "vi";
  const examples = [
    {
      id: "stuck-pixel",
      title: vi ? "Chấm không đổi màu" : "Dot that never changes color",
      body: vi
        ? "Một chấm nhỏ luôn sáng, luôn tối hoặc giữ nguyên màu khi bạn đổi nền."
        : "A tiny dot stays bright, dark, or the same color when you change the background.",
      src: "/defect-examples/dead-pixels.jpg",
      alt: vi ? "Ảnh thật: chấm chết trên màn hình LCD" : "Real photo: dead pixels on an LCD monitor",
      credit: "Rtnf, CC BY-SA 4.0 (Wikimedia Commons)",
      creditUrl: "https://commons.wikimedia.org/wiki/File:Dead-pixels.jpg",
    },
    {
      id: "light-bleed",
      title: vi ? "Vùng sáng loang ở mép" : "Glow bleeding in from an edge",
      body: vi
        ? "Trên nền đen, một góc hoặc cạnh sáng hơn rõ rệt so với phần còn lại."
        : "On a black background, one corner or edge looks noticeably brighter than the rest.",
      src: "/defect-examples/backlight-bleed.jpg",
      alt: vi ? "Ảnh thật: hở sáng viền màn hình trên nền đen" : "Real photo: backlight bleeding on a dark screen",
      credit: "Shepard4711, CC BY-SA 2.0 (Flickr)",
      creditUrl: "https://www.flickr.com/photos/23475847@N03/8238692078",
    },
    {
      id: "color-bands",
      title: vi ? "Màu chuyển thành từng dải" : "Color changes in visible bands",
      body: vi
        ? "Vùng chuyển màu không mượt mà xuất hiện các vạch hoặc nấc tách biệt."
        : "A smooth transition appears as separate stripes or steps instead.",
      src: "/defect-examples/color-banding.png",
      alt: vi ? "Ảnh thật: màu chuyển thành dải vạch" : "Real photo: color gradient reduced to visible bands",
      credit: "Cdang, CC BY-SA 3.0 (Wikimedia Commons)",
      creditUrl: "https://commons.wikimedia.org/wiki/File:Test_degrade.png",
    },
  ];

  return (
    <details className="mt-5 rounded-[10px] border border-border bg-card/70 group">
      <summary className="flex min-h-11 cursor-pointer list-none items-center gap-2 px-4 py-2.5 text-body font-semibold text-foreground marker:content-none">
        <Icon.Eye size={16} className="text-brand-700 dark:text-brand-500" />
        <span>{vi ? "Xem ví dụ lỗi cần tìm" : "See examples of what to look for"}</span>
        <Icon.ChevronDown size={15} className="ml-auto text-muted-foreground transition-transform group-open:rotate-180" />
      </summary>
      <div className="grid gap-3 border-t border-border p-4 sm:grid-cols-3">
        {examples.map((example) => (
          <div key={example.id} className="rounded-lg border border-border bg-background p-3">
            <div className="relative h-20 overflow-hidden rounded-md bg-black">
              <Image src={example.src} alt={example.alt} fill sizes="(min-width: 640px) 33vw, 100vw" className="object-cover" draggable={false} />
            </div>
            <div className="mt-3 text-meta font-bold text-foreground">{example.title}</div>
            <p className="mt-1 text-meta leading-relaxed text-muted-foreground">{example.body}</p>
            <a
              href={example.creditUrl}
              target="_blank"
              rel="noreferrer"
              className="mt-1.5 inline-block text-caption text-muted-foreground underline-offset-2 hover:underline"
            >
              {example.credit}
            </a>
          </div>
        ))}
      </div>
    </details>
  );
}
