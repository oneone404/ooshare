# OOShare - SaaS Cloud Mobile Platform (LDPlayer Optimization)

OOShare là nền tảng quản lý và điều khiển hàng loạt máy giả lập Android (LDPlayer) từ xa qua trình duyệt Web, được tối ưu hóa cho hiệu năng cực cao và băng thông thấp. Hệ thống sử dụng kiến trúc **Zero-UI** cho Host PC và **Cloud-First** cho Dashboard điều khiển.

---

## 🌟 Tính năng nổi bật

- **Zero-UI Authentication**: Host PC tự động đăng nhập ẩn danh khi khởi động, không cần tương tác thủ công.
- **Multi-User Sync (Smart FPS)**: 🧠 Bộ não Cloud tự động điều phối tài nguyên:
  - **60 FPS**: Siêu mượt khi người dùng phóng to (Focus) 1 máy cụ thể.
  - **5 FPS**: Tiết kiệm khi xem ở chế độ Lưới (Grid).
  - **0 FPS (Sleep)**: Tự động ngắt luồng Video khi không có ai đang nhìn để tiết kiệm CPU/Băng thông PC tuyệt đối.
- **Active FPS Badge**: Theo dõi hiệu năng thực tế theo thời gian thực trên từng cửa sổ máy ảo.
- **Low Latency Control**: Điều khiển chạm/vuốt độ trễ cực thấp thông qua ADB Persistent Shell.
- **Binary Frame Streaming**: Truyền tải khung hình nhị phân (32-byte Header ID) giúp Web Dashboard nhận diện máy cực nhanh.

---

## 🛠️ Hướng dẫn khởi chạy (Run Guide)

### 1. Yêu cầu hệ thống
- **.NET 8 SDK** (Để chạy Host PC C#)
- **Node.js (v18+) & npm** (Để chạy SaaS Server)
- **LDPlayer** (Máy tính cần cài đặt và mở sẵn các giả lập)

### 2. Bước 1: Khởi chạy SaaS Cloud Server (Node.js)
Server đóng vai trò là trạm trung chuyển lệnh và lưu trữ dữ liệu thiết bị.
```bash
# Di chuyển vào thư mục SaaS
cd src/OOShare.WebSaaS

# Cài đặt thư viện
npm install

# Khởi tạo cơ sở dữ liệu (Mặc định dùng SQLite)
npx prisma migrate dev --name init

# Chạy Server ở chế độ Development
npm run dev
```
*   **Địa chỉ Dashboard:** [http://localhost:4000](http://localhost:4000)

### 3. Bước 2: Khởi chạy Host PC App (C#)
Ứng dụng này sẽ chạy ẩn trên PC treo máy giả lập.
```bash
# Mở terminal tại thư mục gốc của dự án
dotnet build HostPC.sln

# Chạy ứng dụng Host
dotnet run --project src/HostPC.App
```
*   **Cơ chế:** App tự động đăng nhập và báo cáo danh sách máy lên Cloud ngay khi có kết nối.

### 4. Bước 3: Điều khiển từ Dashboard
*   Mở trình duyệt vào [http://localhost:4000](http://localhost:4000).
*   Đăng nhập tài khoản của bạn.
*   Bạn sẽ thấy danh sách máy Android hiện ra với FPS tương ứng. Bấm phóng to máy bất kỳ để "ép xung" 60FPS và bắt đầu điều khiển.

---

## 🏗️ Kiến trúc kỹ thuật (Architecture)

### Host PC (C# .NET 8)
- **Discovery Service**: Tự động ánh xạ HWND (Cửa sổ Windows) với ADB Port dựa trên PID để đảm bảo điều khiển đúng máy 100%.
- **Capture Engine**: Sử dụng GDI Capture mạnh mẽ, hỗ trợ điều khiển FPS linh hoạt cho từng máy.
- **Command Server**: WebSocket Client duy trì kết nối bền bỉ với Cloud, xử lý lệnh `sync_fps` để điều tiết tài nguyên.

### SaaS Server (Node.js/TypeScript)
- **Prisma ORM**: Quản lý người dùng và trạng thái thiết bị online/offline.
- **WebSocket Relay**: Điều phối hàng nghìn khung hình nhị phân mỗi giây từ Host tới Client.
- **Smart Logic**: Tính toán số lượng người dùng đang focus để gửi bảng `fpsMap` tối ưu nhất cho Host.

### Web Dashboard (Vanilla JS/CSS)
- **Grid Layout**: Hệ thống hiển thị 3 cột hiện đại, tự động thích ứng mobile/PC.
- **Frame Decoder**: Giải mã 32-byte header từ stream nhị phân để vẽ ảnh vào đúng Canvas tương ứng.

---

## 📝 Nhật ký cập nhật
- **06/04/2026**: Hoàn thành hệ thống **Multi-User Focus Sync**. Khắc phục hoàn toàn xung đột khi nhiều người cùng dùng chung 1 Host. 🚀
- **05/04/2026**: Triển khai **Binary Streaming** và **FPS Badge** thời gian thực.
- **04/04/2026**: Hoàn thiện luồng **Zero-UI Auth** cho Host App.

---
## GHI CHÚ
- **Tech stack:** C# (.NET 8) + Node.js (Express/WS)
- **Trạng thái:** Ổn định, hỗ trợ đa người dùng (Stable Release)
