# Facebook Webhook Integration System

Hệ thống xử lý sự kiện Webhook của Facebook được xây dựng dựa trên kiến trúc hướng sự kiện (Event-Driven Architecture) sử dụng Apache Kafka làm message broker trung tâm. Hệ thống tự động tiếp nhận, phân tích bình luận (có tích hợp AI) và phản hồi người dùng trên Facebook.

## 🌟 Tính năng chính

- **Tiếp nhận Webhook thời gian thực**: Xử lý các sự kiện từ Facebook qua Webhook với cơ chế xác thực an toàn (HMAC-SHA256).
- **Phân tích thông minh với AI**: Tích hợp Groq AI (Mixtral) để phân tích ý định và cảm xúc của bình luận.
- **Phát hiện Spam & Lọc nội dung**: Tự động phát hiện các liên kết (URL) và chặn người dùng có dấu hiệu spam.
- **Kiến trúc phân tán & Microservices**: Các dịch vụ hoạt động độc lập, giao tiếp thông qua Kafka giúp tăng khả năng mở rộng.
- **Cơ chế Retry mạnh mẽ**: Hỗ trợ Exponential Backoff cho các tác vụ gọi API thất bại, cùng Dead Letter Queue (DLQ) để xử lý lỗi nghiêm trọng.
- **Monitoring & Alerting**: Theo dõi sức khỏe hệ thống với Prometheus, Alertmanager và Kafka-UI.

## 🏗️ Tổng quan kiến trúc

Kiến trúc bao gồm các luồng xử lý chính:

1. **Webhook Service**: Nhận request từ Facebook, xác thực signature và đẩy thông điệp (`RawEvent`) vào Kafka topic `raw_events`.
2. **Core Service**: Lắng nghe `raw_events`, chạy các bộ lọc spam/URL, gọi AI (Groq) để phân tích ngữ cảnh, sau đó đẩy lệnh (`ReplyCommand`) vào topic `reply_commands`.
3. **Backend API**: Gọi Facebook Graph API để thực hiện trả lời bình luận, ẩn bình luận.
4. **Retry Service**: Quản lý việc gửi lại các request API bị lỗi thông qua các topic `send_retry` và `send_failed`.

_Chi tiết tham khảo thêm tại [ARCHITECTURE.md](ARCHITECTURE.md)._

## 🛠️ Công nghệ sử dụng

- **Ngôn ngữ & Framework**: C#, .NET (ASP.NET Core / Worker Services)
- **Message Broker**: Apache Kafka, Zookeeper
- **Cơ sở dữ liệu**: PostgreSQL
- **Giám sát (Monitoring)**: Prometheus, Alertmanager, Kafka-UI, Kafka-Exporter
- **Containerization**: Docker & Docker Compose
- **Third-party APIs**: Facebook Graph API, Groq Cloud API

## 📂 Cấu trúc thư mục

```text
fb_api/
├── shared-models/         # Các entities & Kafka messages dùng chung
├── infrastructure/        # Cấu hình chung và file tạo DB Schema
├── services/              # Chứa các Microservices (Webhook, Core, API,...)
├── database/              # Chứa file SQL tạo bảng PostgreSQL
├── docker-compose.yml     # Khởi tạo Kafka, Zookeeper, DB, Monitoring
└── ARCHITECTURE.md        # Tài liệu thiết kế kiến trúc chi tiết
```

## 🚀 Hướng dẫn cài đặt và chạy ứng dụng

### 1. Yêu cầu hệ thống

- Docker & Docker Compose
- .NET 8.0 SDK (hoặc phiên bản tương ứng)
- Công cụ quản trị PostgreSQL (DBeaver, pgAdmin, hoặc psql)

### 2. Khởi chạy hạ tầng (Infrastructure)

Mở terminal tại thư mục gốc của dự án và chạy các dịch vụ nền (Kafka, PostgreSQL, Monitoring) bằng Docker Compose:

```bash
docker-compose up -d
```

Các dịch vụ sẽ có mặt tại:

- **Kafka-UI**: http://localhost:8080 (Theo dõi topic, message)
- **Prometheus**: http://localhost:9090
- **PostgreSQL**: `localhost:5432` (User: `fb_api_user`, DB: `fb_api_db`)

### 3. Khởi tạo Cơ sở dữ liệu

Chạy script SQL để tạo các bảng cần thiết trong PostgreSQL:

```bash
psql -h localhost -U fb_api_user -d fb_api_db -f database/schema.sql
```

_(Bạn cũng có thể mở file `database/schema.sql` và chạy query trong công cụ quản lý DB của mình)_

### 4. Cấu hình môi trường

Đảm bảo bạn đã cấu hình các thông tin bí mật trong `infrastructure/appsettings.json` (hoặc cấu hình thông qua Environment Variables) trước khi chạy service:

- `Facebook:VerifyToken`, `AccessToken`, `AppSecret`
- `AiService:ApiKey` (Groq API Key)

### 5. Chạy các Microservices

Mở các terminal riêng biệt để chạy từng dịch vụ:

**Chạy Webhook Service:**

```bash
cd services/webhook-service
dotnet run
```

**Chạy Core Service:**

```bash
cd services/core-service
dotnet run
```

**Chạy Retry Service:**

```bash
cd services/retry-service
dotnet run
```

**Chạy Dashboard API:**

```bash
cd services/dashboard-api
dotnet run
```

## 🚧 Các đầu việc tiếp theo (TODO)
- Viết Integration Test và thiết lập CI/CD.
