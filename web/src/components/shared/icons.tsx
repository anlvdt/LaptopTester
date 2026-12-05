import React from "react";

export interface IconProps extends React.SVGProps<SVGSVGElement> {
  size?: number | string;
  className?: string;
}

const SvgWrap: React.FC<IconProps> = ({ size = 20, className = "", children, ...rest }) => (
  <svg
    width={size}
    height={size}
    viewBox="0 0 24 24"
    fill="none"
    stroke="currentColor"
    strokeWidth="1.6"
    strokeLinecap="round"
    strokeLinejoin="round"
    className={className}
    aria-hidden="true"
    {...rest}
  >
    {children}
  </svg>
);

export const Icon = {
  Laptop: (p: IconProps) => (
    <SvgWrap {...p}>
      <rect x="3" y="5" width="18" height="11" rx="2" />
      <path d="M2 19h20" />
      <path d="M10 19h4" />
    </SvgWrap>
  ),
  Camera: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M14.5 4h-5l-1.5 2H5a2 2 0 0 0-2 2v9a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-3l-1.5-2Z" />
      <circle cx="12" cy="13" r="3.5" />
    </SvgWrap>
  ),
  Mic: (p: IconProps) => (
    <SvgWrap {...p}>
      <rect x="9" y="3" width="6" height="11" rx="3" />
      <path d="M5 11a7 7 0 0 0 14 0" />
      <path d="M12 18v3" />
      <path d="M9 21h6" />
    </SvgWrap>
  ),
  Speaker: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M11 4L6 8H3v8h3l5 4V4Z" />
      <path d="M15.5 8.5a5 5 0 0 1 0 7" />
      <path d="M18.5 5.5a9 9 0 0 1 0 13" />
    </SvgWrap>
  ),
  Keyboard: (p: IconProps) => (
    <SvgWrap {...p}>
      <rect x="2.5" y="6" width="19" height="12" rx="2" />
      <path d="M6 10h.01M10 10h.01M14 10h.01M18 10h.01M6 14h.01M18 14h.01M8 14h8" />
    </SvgWrap>
  ),
  Touchpad: (p: IconProps) => (
    <SvgWrap {...p}>
      <rect x="3" y="4" width="18" height="16" rx="2" />
      <path d="M3 15h18" />
    </SvgWrap>
  ),
  Display: (p: IconProps) => (
    <SvgWrap {...p}>
      <rect x="2.5" y="4" width="19" height="13" rx="2" />
      <path d="M8 21h8M12 17v4" />
    </SvgWrap>
  ),
  Battery: (p: IconProps) => (
    <SvgWrap {...p}>
      <rect x="2.5" y="7" width="16" height="10" rx="2" />
      <path d="M22 11v2" />
      <path d="M6 10v4M9 10v4M12 10v4" />
    </SvgWrap>
  ),
  Network: (p: IconProps) => (
    <SvgWrap {...p}>
      <circle cx="12" cy="5.5" r="2.5" />
      <circle cx="5.5" cy="18" r="2.5" />
      <circle cx="18.5" cy="18" r="2.5" />
      <path d="M10.7 7.7 6.8 15.7" />
      <path d="M13.3 7.7 17.2 15.7" />
      <path d="M8 18h8" />
    </SvgWrap>
  ),
  Check: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M5 12l4.5 4.5L19 7" />
    </SvgWrap>
  ),
  X: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M6 6l12 12M18 6L6 18" />
    </SvgWrap>
  ),
  Alert: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M12 3l10 17H2L12 3Z" />
      <path d="M12 10v4" />
      <circle cx="12" cy="17" r="0.6" fill="currentColor" />
    </SvgWrap>
  ),
  ArrowRight: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M5 12h14M13 6l6 6-6 6" />
    </SvgWrap>
  ),
  ArrowLeft: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M19 12H5M11 6l-6 6 6 6" />
    </SvgWrap>
  ),
  Download: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M12 4v12" />
      <path d="M7 11l5 5 5-5" />
      <path d="M5 20h14" />
    </SvgWrap>
  ),
  Sparkles: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M12 4l1.6 4.4L18 10l-4.4 1.6L12 16l-1.6-4.4L6 10l4.4-1.6L12 4Z" />
      <path d="M19 4v3M17.5 5.5h3" />
      <path d="M5 17v3M3.5 18.5h3" />
    </SvgWrap>
  ),
  ShieldCheck: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6l8-3Z" />
      <path d="M9 12l2 2 4-4" />
    </SvgWrap>
  ),
  Globe: (p: IconProps) => (
    <SvgWrap {...p}>
      <circle cx="12" cy="12" r="9" />
      <path d="M3 12h18" />
      <path d="M12 3a14 14 0 0 1 0 18" />
      <path d="M12 3a14 14 0 0 0 0 18" />
    </SvgWrap>
  ),
  Menu: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M4 7h16M4 12h16M4 17h16" />
    </SvgWrap>
  ),
  Sun: (p: IconProps) => (
    <SvgWrap {...p}>
      <circle cx="12" cy="12" r="4" />
      <path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4" />
    </SvgWrap>
  ),
  Moon: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M21 12.5A9 9 0 1 1 11.5 3a7 7 0 0 0 9.5 9.5Z" />
    </SvgWrap>
  ),
  Clock: (p: IconProps) => (
    <SvgWrap {...p}>
      <circle cx="12" cy="12" r="9" />
      <path d="M12 7v5l3 2" />
    </SvgWrap>
  ),
  Info: (p: IconProps) => (
    <SvgWrap {...p}>
      <circle cx="12" cy="12" r="9" />
      <path d="M12 11v6" />
      <circle cx="12" cy="8" r="0.6" fill="currentColor" />
    </SvgWrap>
  ),
  Play: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M7 4l13 8-13 8V4Z" />
    </SvgWrap>
  ),
  Refresh: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M21 12a9 9 0 1 1-3-6.7" />
      <path d="M21 4v5h-5" />
    </SvgWrap>
  ),
  ChevronRight: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M9 6l6 6-6 6" />
    </SvgWrap>
  ),
  ChevronDown: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M6 9l6 6 6-6" />
    </SvgWrap>
  ),
  Wifi: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M5 12.5a10 10 0 0 1 14 0" />
      <path d="M8.5 15.5a5 5 0 0 1 7 0" />
      <path d="M2 9a14 14 0 0 1 20 0" />
      <circle cx="12" cy="19" r="0.8" fill="currentColor" />
    </SvgWrap>
  ),
  Eye: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12Z" />
      <circle cx="12" cy="12" r="3" />
    </SvgWrap>
  ),
  Lock: (p: IconProps) => (
    <SvgWrap {...p}>
      <rect x="4.5" y="11" width="15" height="9" rx="2" />
      <path d="M8 11V7a4 4 0 0 1 8 0v4" />
    </SvgWrap>
  ),
  Mail: (p: IconProps) => (
    <SvgWrap {...p}>
      <rect x="3" y="5" width="18" height="14" rx="2" />
      <path d="M3 7l9 6 9-6" />
    </SvgWrap>
  ),
  ExternalLink: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M14 4h6v6" />
      <path d="M20 4l-9 9" />
      <path d="M19 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1h5" />
    </SvgWrap>
  ),
  Bolt: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M13 2L4 14h7l-1 8 9-12h-7l1-8Z" />
    </SvgWrap>
  ),
  Printer: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M6 18H4a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2" />
      <path d="M6 9V3h12v6" />
      <rect x="6" y="14" width="12" height="8" rx="1" />
    </SvgWrap>
  ),
  FileText: (p: IconProps) => (
    <SvgWrap {...p}>
      <path d="M6 3h8l4 4v14H6Z" />
      <path d="M14 3v5h5M9 12h6M9 16h6" />
    </SvgWrap>
  ),
};
