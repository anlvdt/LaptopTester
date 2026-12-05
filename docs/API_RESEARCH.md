# LaptopTester - APIs & Services

## APIs đang sử dụng

### 1. Cloudflare Workers AI
- **URL**: https://developers.cloudflare.com/workers-ai/
- **Model**: Llama 3.1 8B Instruct
- **Free Tier**: 10,000 neurons/day (~100-200 requests)
- **Trạng thái**: Tích hợp sẵn với default credentials
- **Dùng cho**: AI phân tích phần cứng, đánh giá laptop cũ, tư vấn game

---

## Hardware Detection

Sử dụng WMI (Windows Management Instrumentation) - built-in Windows, không cần cài đặt:
- CPU, RAM, GPU info
- SMART data cho SSD/HDD
- Battery health
- Temperature monitoring

---

## Game Compatibility

Sử dụng Static Database (VietnamPopularGames):
- 50+ games phổ biến tại Việt Nam
- Offline - không cần internet
- Cập nhật thủ công trong code

---

## Kiến trúc

```
LaptopTester (Portable)
│
├── AI Analysis ─────────► Cloudflare Workers AI
│                          (Llama 3.1 8B, free tier)
│
├── Game Compatibility ──► Static Database (VietnamPopularGames)
│                          (50+ games, offline)
│
└── Hardware Detection ──► WMI
                           (Built-in Windows)
```

---

## Ưu điểm

- Zero Installation - không cần cài thêm gì
- Portable — self-contained, chạy từ USB
- Default Credentials - hoạt động ngay
- Lightweight - không có dependencies nặng
- Offline Game Database - không tốn quota API

---

## APIs đã loại bỏ

### RAWG Video Games Database
- **Lý do loại bỏ**: 
  - Chỉ ~30% games có PC requirements
  - Requirements là text thô, không parse được
  - Tốn quota API không cần thiết
  - Static database đủ dùng cho games phổ biến VN

### Ollama (Local AI)
- **Lý do loại bỏ**: Model quá nặng (2GB+), laptop không chạy nổi

### Groq / OpenRouter
- **Lý do loại bỏ**: Không ổn định, rate limit cao

### Smartmontools
- **Lý do loại bỏ**: Cần cài đặt, không phù hợp portable self-contained
