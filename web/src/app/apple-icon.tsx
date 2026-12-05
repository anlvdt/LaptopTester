import { ImageResponse } from "next/og";

export const size = { width: 180, height: 180 };
export const contentType = "image/png";

export default function AppleIcon() {
  return new ImageResponse(
    <div
      style={{
        alignItems: "center",
        background: "transparent",
        display: "flex",
        height: "100%",
        justifyContent: "center",
        width: "100%",
      }}
    >
      <svg width="180" height="180" viewBox="0 0 512 512" xmlns="http://www.w3.org/2000/svg">
        <rect x="16" y="16" width="480" height="480" rx="104" fill="#009846" />
        <path d="M150 154H362V310H150V154Z" fill="none" stroke="#FFFFFF" strokeWidth="22" strokeLinejoin="round" />
        <path d="M136 330H376L420 386H92L136 330Z" fill="none" stroke="#FFFFFF" strokeWidth="22" strokeLinejoin="round" />
      </svg>
    </div>,
    size,
  );
}
