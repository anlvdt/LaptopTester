/**
 * FAQ content for JSON-LD FAQPage + on-page FAQ section.
 * Kept as data so the same strings are used for structured data and visible
 * HTML, guaranteeing vi/en parity and preventing schema/page mismatch.
 */
import type { FaqItem } from "./structuredData";

export const homeFaqItems: Record<"vi" | "en", FaqItem[]> = {
  vi: [
    {
      question: "LaptopTester Web kiểm tra được những gì trên laptop?",
      answer:
        "Tám mục trong trình duyệt: màn hình (điểm chết, sáng loang), bàn phím, touchpad, camera, micro, loa, trạng thái pin và tốc độ mạng. Trình duyệt không đọc sức khỏe pin hay SMART ổ.",
    },
    {
      question: "Làm sao kiểm tra laptop cũ trước khi mua?",
      answer:
        "Bấm Bắt đầu kiểm tra (khoảng 2–3 phút) để rà lần lượt 8 mục. Kết thúc phiên, mở báo cáo để xem mục đạt, cảnh báo, hoặc chưa chạy.",
    },
    {
      question: "Công cụ này có hoạt động trên macOS và Windows không?",
      answer:
        "Có. Toàn bộ phép đo dùng chuẩn web (Pointer Events, Web Audio, MediaDevices, Battery API, Network Information) nên chạy trên cả MacBook và laptop Windows. Phím Meta hiển thị đúng ký hiệu ⌘ trên macOS và ⊞ trên Windows.",
    },
    {
      question: "Dữ liệu kiểm tra của tôi có được gửi đi đâu không?",
      answer:
        "Phép đo camera, micro, bàn phím và touchpad xử lý ngay trên máy và chỉ lưu trong tab. Bài mạng chủ động gọi Cloudflare và gstatic để ước lượng độ trễ/tốc độ — không kèm dữ liệu cá nhân và không tải script quảng cáo. Đóng tab là xóa kết quả phiên.",
    },
    {
      question: "Kiểm tra màn hình có tìm được điểm chết và sáng loang không?",
      answer:
        "Có. Công cụ mở từng nền màu nguyên bản (đỏ, xanh lá, xanh dương, trắng, đen, xám) ở toàn màn hình cùng một dải chuyển màu, giúp mắt thường dễ phát hiện điểm chết, điểm sáng, bụi sáng và vùng sáng loang (light bleed).",
    },
    {
      question: "Tôi cần cài đặt phần mềm gì không?",
      answer:
        "Không cần. Chỉ cần một trình duyệt hiện đại (Chrome, Edge, Safari, Firefox) mở trang là dùng được ngay trên bất kỳ laptop nào.",
    },
  ],
  en: [
    {
      question: "What does LaptopTester Web check on a laptop?",
      answer:
        "Eight in-browser items: display (dead pixels, backlight bleed), keyboard, touchpad, camera, microphone, speakers, battery state, and network speed. The browser cannot read battery health or drive SMART.",
    },
    {
      question: "How do I check a used laptop before buying?",
      answer:
        "Tap Start checking (about 2–3 minutes) to run all 8 items. After the session, open the report to see what passed, warned, or was not run.",
    },
    {
      question: "Does this work on both macOS and Windows laptops?",
      answer:
        "Yes. All measurements use web standards (Pointer Events, Web Audio, MediaDevices, Battery API, Network Information), so they work on MacBooks and Windows laptops alike. The Meta key shows ⌘ on macOS and ⊞ on Windows.",
    },
    {
      question: "Is my test data sent anywhere?",
      answer:
        "Camera, microphone, keyboard, and touchpad measurements stay on this device and in the current tab. The network check calls Cloudflare and gstatic to estimate latency and download speed — no personal data is attached and no ad scripts are loaded. Closing the tab clears the session results.",
    },
    {
      question: "Can it find dead pixels and backlight bleed?",
      answer:
        "Yes. The tool opens each full-screen solid color (red, green, blue, white, black, gray) plus a color band, making it easy for the eye to spot dead pixels, stuck pixels, dust spots, and backlight bleed zones.",
    },
    {
      question: "Do I need to install any software?",
      answer:
        "No. Any modern browser (Chrome, Edge, Safari, Firefox) can open the page and start testing on any laptop.",
    },
  ],
};

export const quickTestHowTo: Record<
  "vi" | "en",
  { name: string; description: string; steps: string[] }
> = {
  vi: {
    name: "Cách kiểm tra nhanh laptop trong 2–3 phút",
    description:
      "Hướng dẫn chạy phiên kiểm tra nhanh LaptopTester Web: 8 mục (màn hình, bàn phím, touchpad, camera, micro, loa, pin, mạng) trong trình duyệt, không cần cài đặt.",
    steps: [
      "Mở trang Kiểm tra nhanh và cho phép các quyền trình duyệt được yêu cầu (camera, micro, thông báo trạng thái).",
      "Kiểm tra màn hình: mở từng nền màu toàn màn hình và quan sát điểm chết, sáng loang; chuyển màu bằng phím mũi tên hoặc chạm vào màn hình.",
      "Kiểm tra bàn phím: nhấn thử từng phím; phím đã nhấn được đánh dấu trên sơ đồ bàn phím ảo.",
      "Kiểm tra touchpad: rê con trỏ qua các góc, nhấp trái, nhấp phải và cuộn; xác nhận bạn đang dùng touchpad tích hợp.",
      "Kiểm tra camera: cho phép quyền camera và quan sát độ rõ, màu sắc và độ ổn định của hình ảnh.",
      "Kiểm tra micro: cho phép quyền micro, nói thử và nghe lại bản ghi.",
      "Kiểm tra loa: phát thử từng kênh trái/phải và xác nhận tiếng rõ, đúng vị trí, không rè.",
      "Kiểm tra pin: đối chiếu mức pin và trạng thái sạc hiển thị với trạng thái thực tế của máy.",
      "Kiểm tra mạng: khởi động phép đo để xem độ phản hồi và tốc độ tải ước lượng.",
      "Kết thúc phiên và xem báo cáo tổng hợp kết quả tất cả các mục.",
    ],
  },
  en: {
    name: "How to run a quick laptop check in 2–3 minutes",
    description:
      "Guide to the LaptopTester Web quick test: 8 checks (display, keyboard, touchpad, camera, microphone, speakers, battery, network) in the browser, no installation required.",
    steps: [
      "Open the Quick Test page and grant the requested browser permissions (camera, microphone, status notifications).",
      "Display check: open each full-screen solid color and look for dead pixels and backlight bleed; change colors with arrow keys or by tapping the screen.",
      "Keyboard check: press each key; pressed keys light up on the virtual keyboard layout.",
      "Touchpad check: sweep the cursor through the corners, click left, click right, and scroll; confirm you are using the built-in touchpad.",
      "Camera check: grant camera permission and observe image clarity, color, and stability.",
      "Microphone check: grant microphone permission, speak, and play back the recording.",
      "Speaker check: play each left/right channel and confirm sound is clear, correctly positioned, and free of crackle.",
      "Battery check: compare the displayed battery level and charging state with the machine's actual state.",
      "Network check: start the measurement to see responsiveness and estimated download speed.",
      "Finish the session and review the summary report covering all checks.",
    ],
  },
};
