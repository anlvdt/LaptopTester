"use client";

/**
 * App-shell scroll host. The page itself never scrolls — this element does.
 * Light/dark theming is driven purely by `<html>.dark` (set before hydrate in
 * instrumentation-client.ts; html defaults to dark); globals.css scopes light-mode surfaces with
 * `html:not(.dark) #main-content`, so no JS class juggling is needed here.
 */
export default function MainThemeWrapper({ children }: { children: React.ReactNode }) {
  return (
    <div
      id="main-content"
      tabIndex={-1}
      className="flex-1 min-h-0 overflow-y-auto overscroll-contain bg-background text-foreground transition-colors duration-200"
    >
      {/* min-h-full keeps the footer at the bottom of the scrollport on short
          pages (empty report, legal). On tall pages the column grows and the
          footer stays after the content. */}
      <div className="flex min-h-full flex-col">{children}</div>
    </div>
  );
}
