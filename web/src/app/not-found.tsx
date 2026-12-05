import Link from "next/link";

/**
 * Root 404 when no locale segment is available (or middleware could not resolve one).
 * Links go to default VI routes and EN alternatives.
 */
export default function RootNotFound() {
  return (
    <div className="mx-auto flex min-h-[70vh] max-w-3xl flex-col justify-center px-5 sm:px-8 py-12">
      <div className="rounded-[8px] border border-border bg-card p-6 sm:p-8">
        <span className="inline-flex items-center rounded-full border border-[#16A34A]/35 bg-[#16A34A]/10 px-2.5 py-1 text-meta font-semibold text-[#16A34A]">
          404
        </span>
        <h1 className="mt-4 text-page font-bold tracking-tight text-[#0F172A] dark:text-zinc-100">
          Không tìm thấy trang / Page not found
        </h1>
        <p className="mt-3 text-body leading-relaxed text-[#64748B] dark:text-zinc-400">
          Đường dẫn này không tồn tại. Chọn ngôn ngữ để quay về LaptopTester Web.
          <br />
          This path does not exist. Pick a language to return to LaptopTester Web.
        </p>
        <div className="mt-6 flex flex-wrap gap-3">
          <Link
            href="/vi"
            className="inline-flex min-h-11 items-center justify-center rounded-[8px] bg-[#16A34A] px-4 text-sm font-semibold text-[#052E16] transition-colors hover:opacity-90 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#16A34A] focus-visible:ring-offset-2"
          >
            Trang chủ (VI)
          </Link>
          <Link
            href="/en"
            className="inline-flex min-h-11 items-center justify-center rounded-[8px] border border-border bg-background px-4 text-sm font-semibold text-foreground transition-colors hover:bg-muted/50 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#16A34A] focus-visible:ring-offset-2"
          >
            Home (EN)
          </Link>
          <Link
            href="/vi/test"
            className="inline-flex min-h-11 items-center justify-center rounded-[8px] border border-transparent px-4 text-sm font-semibold text-muted-foreground transition-colors hover:border-border hover:bg-muted/40 hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#16A34A] focus-visible:ring-offset-2"
          >
            Kiểm tra / Tests
          </Link>
        </div>
      </div>
    </div>
  );
}
