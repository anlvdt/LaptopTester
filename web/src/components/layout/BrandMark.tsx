/** LaptopTester Web brand mark — browser-screening laptop and observation frame. */

interface BrandMarkProps {
  className?: string;
  title?: string;
}

export default function BrandMark({
  className = "h-8 w-8 rounded-lg",
  title = "LaptopTester Web",
}: BrandMarkProps) {
  return (
    // eslint-disable-next-line @next/next/no-img-element -- brand asset from /public
    <img
      src="/laptopia-mark.svg"
      alt={title}
      width={32}
      height={32}
      className={className}
      draggable={false}
      decoding="async"
    />
  );
}
