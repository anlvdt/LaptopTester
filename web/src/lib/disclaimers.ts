export type DisclaimerKind =
  | "diagnostics"
  | "display"
  | "keyboard"
  | "touchpad"
  | "media"
  | "camera"
  | "microphone"
  | "speaker"
  | "battery"
  | "network"
  | "quick"
  | "report"
  | "valuation";

export interface DisclaimerCopy {
  title: string;
  body: string;
  points?: string[];
}

type LocalizedDisclaimer = Record<"vi" | "en", DisclaimerCopy>;

export const DISCLAIMERS: Record<DisclaimerKind, LocalizedDisclaimer> = {
  diagnostics: {
    vi: {
      title: "Giới hạn sàng lọc",
      body: "LaptopTester Web là công cụ sàng lọc trong trình duyệt, không phải phòng lab hay chứng nhận máy không lỗi.",
      points: [
        "Kết quả dựa trên dữ liệu trang web ghi nhận và những gì bạn tự xác nhận.",
        "Mục nào trình duyệt không quan sát được sẽ được ghi là chưa khả dụng hoặc cần kiểm tra bằng công cụ hệ điều hành.",
      ],
    },
    en: {
      title: "Screening limits",
      body: "LaptopTester Web is a browser-based screening tool, not a lab test or a certification that a device is defect-free.",
      points: [
        "Results come from data recorded by the website and what you confirm yourself.",
        "Anything the browser cannot observe is marked unavailable or needs OS-level verification.",
      ],
    },
  },
  display: {
    vi: {
      title: "Giới hạn kiểm tra màn hình",
      body: "Các nền màu giúp bạn tự tìm chấm lỗi, vùng sáng loang và màu hiển thị bất thường. Trang web không thể tự nhìn thấy lỗi trên mặt kính.",
    },
    en: {
      title: "Display test limits",
      body: "Color backgrounds help you find stuck dots, edge glow, and unusual colors. The website cannot see defects on the physical panel by itself.",
    },
  },
  keyboard: {
    vi: {
      title: "Giới hạn kiểm tra bàn phím",
      body: "Bài kiểm tra ghi nhận các phím bạn bấm và cảnh báo dấu hiệu bị giữ hoặc tự lặp. Một lần không ghi nhận chưa đủ để kết luận phím đã hỏng.",
    },
    en: {
      title: "Keyboard test limits",
      body: "This records the keys you press and flags signs of long holds or repeated input. One missed event is not enough to conclude that a key is broken.",
    },
  },
  touchpad: {
    vi: {
      title: "Giới hạn kiểm tra touchpad",
      body: "Trang web ghi nhận thao tác rê, nhấp và cuộn nhưng không biết chắc bạn dùng bàn rê hay chuột rời. Hãy tháo chuột rời và tự xác nhận khi cần.",
    },
    en: {
      title: "Touchpad test limits",
      body: "The website records movement, clicks, and scrolling but cannot know whether you used the touchpad or an external mouse. Unplug external mice and confirm when needed.",
    },
  },
  media: {
    vi: {
      title: "Quyền camera/micro",
      body: "Trình duyệt sẽ hỏi quyền trước khi mở camera hoặc micro. Dữ liệu được xử lý trong phiên kiểm tra và track media sẽ được dừng khi rời bài kiểm tra.",
    },
    en: {
      title: "Camera/microphone permission",
      body: "Your browser asks permission before opening camera or microphone. Data is processed during the test session and media tracks are stopped when you leave the test.",
    },
  },
  camera: {
    vi: {
      title: "Giới hạn kiểm tra camera",
      body: "Trang web kiểm tra camera có gửi hình ổn định hay không. Bạn vẫn cần tự xem độ rõ, màu sắc và bụi trên ống kính.",
    },
    en: {
      title: "Camera test limits",
      body: "The website checks whether the camera delivers stable video. You still need to inspect sharpness, color, and lens dust yourself.",
    },
  },
  microphone: {
    vi: {
      title: "Giới hạn kiểm tra micro",
      body: "Trang web kiểm tra micro có bắt được giọng và có dấu hiệu quá nhỏ hoặc vỡ tiếng hay không. Đây không phải phép đo âm thanh chuyên dụng.",
    },
    en: {
      title: "Microphone test limits",
      body: "The website checks whether the microphone detects speech and shows signs of being too quiet or clipped. This is not a professional audio measurement.",
    },
  },
  speaker: {
    vi: {
      title: "Giới hạn kiểm tra loa",
      body: "LaptopTester Web phát âm thanh trái/phải và vài cao độ để bạn tự xác nhận tiếng có đúng bên, đủ rõ và không rè.",
    },
    en: {
      title: "Speaker test limits",
      body: "LaptopTester Web plays left/right sounds and several pitches so you can confirm that they come from the correct side and sound clear.",
    },
  },
  battery: {
    vi: {
      title: "Giới hạn kiểm tra pin",
      body: "Trang web chỉ có thể đọc mức pin, trạng thái sạc và thời gian ước tính trên một số trình duyệt.",
      points: [
        "Không đọc được sức khỏe pin, số chu kỳ sạc, dung lượng thiết kế hay pin phồng qua trình duyệt.",
        "Tốc độ xả trong phiên ngắn chỉ là quan sát, không phải đo dung lượng pin.",
      ],
    },
    en: {
      title: "Battery test limits",
      body: "The website can only read charge level, charging state, and time estimates in supported browsers.",
      points: [
        "Battery health, cycle count, design capacity, and swelling are not available from the browser.",
        "Drain rate during a short session is an observation, not a capacity measurement.",
      ],
    },
  },
  network: {
    vi: {
      title: "Giới hạn kiểm tra mạng",
      body: "Bài kiểm tra thử thời gian phản hồi và tải một lượng dữ liệu mẫu qua web. Kết quả có thể thay đổi theo thời điểm và máy chủ thử nghiệm.",
      points: ["Hãy chạy lại nếu kết quả khác nhiều so với trải nghiệm sử dụng thực tế."],
    },
    en: {
      title: "Network test limits",
      body: "This test checks web response time and downloads a small data sample. Results can change with time and the test server.",
      points: ["Run it again if the result differs greatly from your actual browsing experience."],
    },
  },
  quick: {
    vi: {
      title: "Giới hạn kiểm tra nhanh",
      body: "Kiểm tra nhanh là luồng sàng lọc nhanh. Nó kết hợp số đo trình duyệt với xác nhận thủ công và không thay thế kiểm tra chi tiết từng linh kiện.",
    },
    en: {
      title: "Quick Test limits",
      body: "Quick Test is a fast screening flow. It combines browser readings with your confirmation and does not replace dedicated component checks.",
    },
  },
  report: {
    vi: {
      title: "Tính trung thực của báo cáo",
      body: "Báo cáo là bản ghi phiên sàng lọc, không phải chứng nhận kỹ thuật, kiểm định chất lượng hay bảo hành tình trạng máy.",
      points: [
        "Điểm sàng lọc chỉ là tóm tắt ước lượng từ các mục đã chạy, không phải chứng nhận chất lượng máy.",
        "Kết quả bỏ qua/chưa hỗ trợ phải hiểu là chưa có dữ liệu, không phải đạt.",
      ],
    },
    en: {
      title: "Report honesty",
      body: "This report is a screening-session record, not a technical certification, quality inspection, or warranty of device condition.",
      points: [
        "The screening score is only an estimated summary of completed checks, not a device-quality certification.",
        "Skipped/unsupported results mean no data, not a pass.",
      ],
    },
  },
  valuation: {
    vi: {
      title: "Giới hạn tham khảo",
      body: "Thông tin tham khảo chỉ dùng để sàng lọc và cần được đối chiếu với tình trạng thực tế của thiết bị.",
      points: [
        "Hãy đối chiếu model, cấu hình và tình trạng thực tế khi cần.",
        "Tình trạng pin, màn hình, ngoại hình, phụ kiện và lịch sử sửa chữa có thể ảnh hưởng mạnh đến quyết định.",
      ],
    },
    en: {
      title: "Reference limits",
      body: "Reference information is only for screening and should be checked against the actual device condition.",
      points: [
        "Cross-check model, specs, and actual condition when needed.",
        "Battery, display, cosmetics, accessories, and repair history can strongly affect the decision.",
      ],
    },
  },
};

export function getDisclaimer(kind: DisclaimerKind, lang: "vi" | "en"): DisclaimerCopy {
  return DISCLAIMERS[kind][lang];
}
