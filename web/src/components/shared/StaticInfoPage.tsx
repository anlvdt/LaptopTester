import { Link } from "@/i18n/navigation";

export default function StaticInfoPage({
  title,
  paragraphs,
}: {
  title: string;
  paragraphs: string[];
}) {
  return (
    <div className="mx-auto max-w-3xl px-5 sm:px-8 py-12">
      <Link
        href="/"
        className="-ml-2 inline-flex min-h-10 items-center rounded-lg border border-transparent px-2.5 text-sm font-semibold text-muted-foreground transition-colors hover:border-border hover:bg-muted/40 hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-brand-500 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-zinc-950 cursor-pointer"
      >
        ← LaptopTester Web
      </Link>
      <h1 className="mt-6 text-page font-bold tracking-tight text-foreground">
        {title}
      </h1>
      <div className="mt-6 space-y-4 text-body leading-relaxed text-muted-foreground">
        {paragraphs.map((p, i) => (
          <p key={i}>{p}</p>
        ))}
      </div>
    </div>
  );
}
