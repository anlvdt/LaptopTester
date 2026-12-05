export type DisplayTestResult = "pass" | "fail" | "skip" | "pending";

export interface DisplayTest {
  id: string;
  nameVi: string;
  nameEn: string;
  descVi: string;
  instructionVi: string;
  instructionEn: string;
  backgroundColor?: string;
  patternType?: "solid" | "gradient" | "checker" | "moving" | "text" | "calibration";
  result: DisplayTestResult;
}

export const DISPLAY_TESTS: Omit<DisplayTest, "result">[] = [
  {
    id: "black",
    nameVi: "Màu Đen",
    nameEn: "Pure Black",
    descVi: "Sàng lọc thị giác trên nền đen — bạn tự quan sát hở sáng",
    instructionVi: "Nhìn kỹ màn hình. Có vùng sáng bất thường (hở sáng) nào ở viền hay góc không?",
    instructionEn: "Visual screening on black — look for abnormal bright areas (backlight bleed) at the edges or corners.",
    backgroundColor: "#000000",
    patternType: "solid",
  },
  {
    id: "white",
    nameVi: "Màu Trắng",
    nameEn: "Pure White",
    descVi: "Sàng lọc thị giác trên nền trắng — bạn tự quan sát vùng tối bất thường",
    instructionVi: "Tìm vùng tối hoặc mờ bất thường (bụi màn hình, vết lỗi) trên màn hình.",
    instructionEn: "Visual screening on white — look for abnormal dark or dim areas (dust, defects) on the screen.",
    backgroundColor: "#FFFFFF",
    patternType: "solid",
  },
  {
    id: "red",
    nameVi: "Màu Đỏ",
    nameEn: "Pure Red",
    descVi: "Kiểm tra sub-pixel đỏ",
    instructionVi: "Tìm điểm xanh hoặc xanh lá không bình thường trên nền đỏ rực.",
    instructionEn: "Look for abnormal blue or green spots on the solid red background.",
    backgroundColor: "#FF0000",
    patternType: "solid",
  },
  {
    id: "green",
    nameVi: "Màu Xanh Lá",
    nameEn: "Pure Green",
    descVi: "Kiểm tra sub-pixel xanh lá",
    instructionVi: "Tìm điểm đỏ hoặc xanh dương không bình thường trên nền xanh lá.",
    instructionEn: "Look for abnormal red or blue spots on the solid green background.",
    backgroundColor: "#00FF00",
    patternType: "solid",
  },
  {
    id: "blue",
    nameVi: "Màu Xanh Dương",
    nameEn: "Pure Blue",
    descVi: "Kiểm tra sub-pixel xanh dương",
    instructionVi: "Tìm điểm đỏ hoặc xanh lá không bình thường trên nền xanh dương.",
    instructionEn: "Look for abnormal red or green spots on the solid blue background.",
    backgroundColor: "#0000FF",
    patternType: "solid",
  },
  {
    id: "gradient",
    nameVi: "Gradient Màu",
    nameEn: "Color Gradient",
    descVi: "Kiểm tra độ đồng đều màu sắc và banding",
    instructionVi: "Quan sát dải chuyển màu cầu vồng. Chuyển màu có mịn đều không hay bị các dải sọc đứt quãng?",
    instructionEn: "Observe the rainbow gradient. Are colour transitions smooth or are there visible banding steps?",
    patternType: "gradient",
  },
  {
    id: "calibration",
    nameVi: "Hiệu Chuẩn & Tương Phản",
    nameEn: "Contrast & Calibration Matrix",
    descVi: "Kiểm tra dải sắc xám, chi tiết vùng sáng/tối và độ méo hình học",
    instructionVi: "Quan sát bảng xám bên trên. Các khối gần đen và gần trắng giúp sàng lọc khả năng phân biệt chi tiết vùng tối/sáng; mẫu trình duyệt không thể chứng minh độ chính xác màu của panel.",
    instructionEn: "Observe the greyscale wedge above. Near-black and near-white blocks help screen shadow/highlight detail; browser-rendered patterns cannot prove panel colour accuracy.",
    patternType: "calibration",
  },
  {
    id: "checker",
    nameVi: "Ô Cờ Vua",
    nameEn: "Checkerboard",
    descVi: "Quan sát độ sắc nét của mẫu tương phản",
    instructionVi: "Các ô đen trắng có phân cực rõ ràng, sắc nét và không bị mờ viền nhòe nhoẹt không?",
    instructionEn: "Are the black and white squares crisp with sharp edges, without blurring or smearing?",
    patternType: "checker",
  },
  {
    id: "ghosting",
    nameVi: "Ghosting",
    nameEn: "Motion Ghosting",
    descVi: "Kiểm tra vệt mờ khi chuyển động",
    instructionVi: "Hình vuông di chuyển tốc độ cao có để lại vệt đuôi mờ (ghosting) phía sau không?",
    instructionEn: "Does the fast-moving square leave a visible trail (ghosting) behind it?",
    patternType: "moving",
  },
];

export function initTestResults(): DisplayTest[] {
  return DISPLAY_TESTS.map((t) => ({ ...t, result: "pending" as const }));
}
