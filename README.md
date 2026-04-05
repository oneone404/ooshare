# HOST PC - Quản lý & Điều khiển LDPlayer Instances

## Mục tiêu tổng thể

Host PC phải làm được 6 việc:

1. Phát hiện từng LD riêng (auto-refresh)
2. Lấy hình từng LD (DXGI / PrintWindow, không dùng ADB)
3. Chọn 1 LD để stream chính
4. Nhận lệnh điều khiển cho đúng LD
5. Quản lý trạng thái từng LD
6. Sẵn sàng để sau này nối client vào

---

## PLAN TỔNG THỂ HOST PC

### Phase 0 -- Chốt kiến trúc & Setup project

**Mục tiêu:** Quyết định nền móng trước khi code sâu.

**Nhiệm vụ:**

- Chọn ngôn ngữ host: **C# (.NET 8)**
  - WinAPI capture (DXGI/BitBlt) dễ gọi nhất từ C#
  - ADB process spawn đơn giản
  - UI host sẵn bằng WPF/WinUI, không cần framework web
  - Tốc độ phát triển nhanh nhất
- Chốt kiểu kiến trúc:
  - Manager trung tâm
  - Mỗi LD là một `InstanceSession`
- Chốt hướng capture:
  - **DXGI Desktop Duplication** (chính) + **PrintWindow** (fallback khi minimize)
- Chốt hướng input:
  - ADB persistent shell session per instance (giữ connection mở, gửi lệnh qua stdin)
- Chốt giao tiếp nội bộ:
  - Command bus / queue nội bộ giữa các module
- Chốt giao tiếp với client:
  - **WebSocket** (bidirectional, hỗ trợ cả binary frame và text command)

**Kết quả cần có:**

- Sơ đồ module
- Danh sách class chính
- Format dữ liệu giữa các module
- Project solution đã setup xong

---

### Phase 1 -- Instance Discovery

**Mục tiêu:** Host biết máy đang có bao nhiêu LD và từng cái là cái nào.

**Nhiệm vụ:**

- Quét process LDPlayer đang chạy
- Lấy danh sách window handle của từng LD
- Lấy thông tin mỗi instance:
  - Tên instance
  - PID
  - HWND
  - Kích thước cửa sổ
  - Trạng thái visible/minimized
- Quét `adb devices`
- Map từng LD window với đúng ADB serial
  - **Dùng port forwarding** (LDPlayer dùng port `5555 + index*2`) để map chính xác
  - Không chỉ dựa vào title -- xác minh chéo bằng port + PID
- **Auto-refresh bằng polling** (mặc định 3s) hoặc WMI event để phát hiện LD mới mở/tắt

**Output:**

Mỗi instance có object kiểu:

```
InstanceInfo
  - instanceId
  - displayName
  - hwnd
  - pid
  - adbSerial
  - adbPort
  - bounds
  - isOnline
  - isVisible
```

**Done khi nào:**

- Host hiện được danh sách LD1, LD2, LD3...
- Bấm refresh không loạn mapping
- Tắt/mở LD thì danh sách tự cập nhật đúng (auto-refresh)
- Map LD-ADB đúng 100% bằng xác minh chéo port + PID

---

### Phase 2 -- Instance Registry + State Manager

**Mục tiêu:** Có bộ não quản lý toàn bộ LD.

**Nhiệm vụ:**

- Tạo `InstanceRegistry`
- Lưu toàn bộ instance đang online
- Theo dõi trạng thái:
  - online / offline
  - selected
  - streaming
  - preview only
  - disconnected
  - adb_error
- Xử lý event:
  - LD mới mở
  - LD bị tắt
  - LD đổi size
  - LD đổi title
  - ADB mất kết nối / reconnect

**Output:**

Một manager trung tâm có thể trả lời:

- Hiện có bao nhiêu LD
- LD nào đang active
- LD nào có ADB lỗi
- LD nào đang stream

**Done khi nào:**

- Trạng thái từng LD rõ ràng
- Không bị trùng instance
- Tắt 1 LD không làm crash cả host
- Event-driven: thay đổi trạng thái tự phản ánh ngay

---

### Phase 3 -- ADB Input Engine + Coordinate Mapper

**Mục tiêu:** Điều khiển đúng từng LD riêng, với tọa độ chính xác.

**Nhiệm vụ -- Input Engine:**

- Tạo `AdbService`
- **Dùng persistent ADB shell session**: mở 1 shell connection per instance, gửi lệnh liên tục qua stdin
  - Giảm latency từ ~100-150ms (spawn process) xuống ~10-20ms
  - Fallback: spawn process nếu persistent session bị đứt
- Các lệnh cơ bản:
  - `tap(x, y)`
  - `swipe(x1, y1, x2, y2, duration)`
  - `keyevent(code)`
  - `text(input)`
  - `back()`
  - `home()`
  - `appSwitch()`
- Xử lý theo `instanceId` -> map ra `adbSerial`
- Có retry ngắn nếu ADB timeout
- Có timeout cứng (3s) để tránh treo

**Nhiệm vụ -- Coordinate Mapper:**

- Thiết kế hệ tọa độ chuẩn (normalized 0.0-1.0 hoặc pixel-based)
- Có 2 kiểu map:
  - Từ preview UI host sang LD
  - Từ stream resolution sang LD resolution
- Xử lý:
  - Letterbox
  - Aspect ratio khác nhau
  - Xoay màn hình nếu có

**Output:**

- Chọn LD1, tap chỉ ăn LD1. LD2 không bị ảnh hưởng
- Client tap `(120, 300)` on streamed frame `1280x720` -> map to LD real surface `960x540` -> adb tap đúng điểm

**Done khi nào:**

- Test 100 lần không click nhầm instance
- ADB mất kết nối thì báo lỗi rõ, tự reconnect
- Click giữa màn hình đúng giữa LD
- Resize preview vẫn không lệch tọa độ
- Persistent session duy trì ổn định

---

### Phase 4 -- Capture Engine + Frame Pipeline

**Mục tiêu:** Lấy được hình từng LD mượt và ổn định, đưa vào pipeline sạch.

**Nhiệm vụ -- Capture Engine:**

- Tạo module capture theo HWND
- **DXGI Desktop Duplication API** làm phương thức chính
  - Hiệu năng cao, GPU-accelerated
  - Hỗ trợ capture ở tốc độ cao (60fps+)
- **PrintWindow** làm fallback khi LD bị minimize
  - Chậm hơn nhưng hoạt động khi window không visible
- Hỗ trợ:
  - start capture
  - stop capture
  - pause capture
  - resize capture
- Tách 2 mode:
  - **preview mode**: fps thấp (2-5 fps)
  - **active mode**: fps cao (30-60 fps)
- Đồng bộ khi window resize/minimize
- **Dirty rect tracking**: chỉ capture vùng thay đổi khi có thể

**Nhiệm vụ -- Frame Pipeline:**

- Thiết kế `FramePacket`:
  ```
  FramePacket
    - instanceId
    - width
    - height
    - timestamp
    - frameIndex
    - pixelData (byte[])
    - isDirtyRect
  ```
- Tạo ring buffer ngắn cho mỗi instance (3-5 frames)
- Có cơ chế drop frame cũ nếu buffer đầy (luôn ưu tiên frame mới nhất)
- Không để tích buffer lâu

**Output:**

Luồng rõ ràng:

```
Capture -> FrameRingBuffer -> Encoder / Preview
```

**Done khi nào:**

- Mỗi LD có frame source riêng
- Host xem được preview từng LD
- Chọn 1 LD thì tăng FPS cho LD đó
- Preview ổn định, chuyển LD active không bị đơ
- Không dùng ADB để lấy ảnh
- Frame không bị backlog dài
- Active instance luôn ưu tiên frame mới nhất
- Không leak RAM

---

### Phase 5 -- Preview UI cho Host

**Mục tiêu:** Có giao diện quản lý host để test dễ.

**Nhiệm vụ:**

Làm UI host (WPF/WinUI) có:

- Danh sách LD bên trái (sidebar)
- Preview thumbnail từng LD (dùng `WritableBitmap` hoặc `CanvasControl`)
- **Dirty rect rendering**: chỉ vẽ lại vùng thay đổi, tiết kiệm CPU
- Trạng thái mỗi LD:
  - online / offline
  - adb ok / lỗi
  - capture ok / lỗi
  - streaming / idle
- Các nút chức năng:
  - refresh instances
  - start preview
  - select active
  - test tap
  - test swipe
  - start stream mock
- Log panel phía dưới (real-time log)
- Metrics panel:
  - FPS capture hiện tại
  - Latency input
  - RAM usage

**Output:**

- App host có UI quản trị rõ ràng
- Dễ debug từng module

**Done khi nào:**

- Nhìn UI là biết LD nào sống/chết
- Chọn LD active bằng 1 click
- Metrics hiển thị real-time

---

### Phase 6 -- Local Stream Mock

**Mục tiêu:** Chưa cần client thật, nhưng host phải giả lập được việc stream.

**Nhiệm vụ:**

- Chọn 1 active instance
- Đưa frame active sang "stream pipeline giả"
- Có thống kê:
  - FPS capture
  - Frame dropped
  - Latency queue
  - Bandwidth estimation
- Có thể lưu ra local preview window hoặc local WebSocket test

**Output:**

- Xác nhận pipeline từ capture sang output đã ổn
- Chưa cần mạng thật vẫn test được hiệu năng

**Done khi nào:**

- Active instance chạy liên tục ổn định
- Đổi LD đang stream không crash
- Thống kê FPS/latency chính xác

---

### Phase 7 -- Command Server (WebSocket)

**Mục tiêu:** Chuẩn bị cổng để client sau này kết nối.

**Nhiệm vụ:**

- Tạo WebSocket server cục bộ
- Cho phép client hoặc tool test gửi lệnh:
  - `list_instances`
  - `select_instance`
  - `tap`
  - `swipe`
  - `keyevent`
  - `get_preview_info`
  - `start_stream`
  - `stop_stream`
- Thiết kế message schema JSON:

```json
// Request
{
  "id": "req_001",
  "type": "tap",
  "instanceId": "ld_02",
  "payload": {
    "x": 520,
    "y": 330
  }
}

// Response
{
  "id": "req_001",
  "status": "ok",
  "data": null
}
```

- Auth cơ bản (token-based)
- Binary channel cho frame data (WebSocket binary frame)

**Output:**

- Host đã có API nội bộ qua WebSocket
- Sau này client chỉ cần nối vào

**Done khi nào:**

- Dùng tool test (wscat / Postman) gửi lệnh được
- Host route lệnh đúng instance
- Binary frame gửi được qua WebSocket

---

### Phase 8 -- Error Recovery & Watchdog

**Mục tiêu:** Host chạy ổn định lâu dài, tự phục hồi khi có lỗi.

**Nhiệm vụ:**

- **Watchdog** cho từng module:
  - Capture Engine: tự restart nếu DXGI mất kết nối
  - ADB Service: tự reconnect persistent session nếu bị đứt
  - WebSocket Server: tự restart nếu crash
- **Health check** định kỳ (mỗi 5s):
  - ADB connection còn sống?
  - Capture còn hoạt động?
  - Frame pipeline có bị stuck?
- **Auto-recovery**:
  - ADB mất -> đợi 3s -> retry -> nếu fail 3 lần -> đánh dấu `adb_error`
  - Capture fail -> switch sang fallback (PrintWindow) -> thử DXGI lại sau 10s
  - Module crash -> restart module đó, không restart cả app
- **Graceful degradation**:
  - 1 LD lỗi không ảnh hưởng các LD khác
  - Network lỗi không ảnh hưởng local preview

**Output:**

- Host chạy liên tục 24h không cần can thiệp thủ công
- Mọi lỗi đều được log rõ ràng

**Done khi nào:**

- Rút dây ADB -> host báo lỗi -> cắm lại -> tự reconnect
- Kill 1 module -> tự restart trong 5s
- Chạy 24h liên tục không leak, không crash

---

### Phase 9 -- Performance Tuning

**Mục tiêu:** Host nhẹ, mượt, không tụt dần theo thời gian.

**Nhiệm vụ:**

- Đo CPU từng module
- Đo RAM (target: <200MB cho 10 instances)
- Đo độ trễ capture -> preview (<50ms)
- Giới hạn queue / ring buffer
- Bỏ frame cũ aggressive
- Tối ưu số luồng (thread pool sizing)
- Ưu tiên active instance
- Background instance giảm FPS (2-5 fps)
- **Object pooling** cho FramePacket (tránh GC pressure)
- **Memory-mapped file** nếu cần chia sẻ frame giữa process

**Output:**

- Host chạy nhiều LD nhưng vẫn ổn
- Không tăng RAM vô hạn
- Active instance luôn mượt hơn preview

**Done khi nào:**

- 10 LD chạy đồng thời, CPU <30%, RAM <200MB
- Active instance giữ 30fps+ ổn định
- Chạy 1 giờ RAM không tăng quá 10%

---

## CHIA NHIỆM VỤ THEO MODULE

| # | Module | Phụ trách |
|---|--------|-----------|
| 1 | **Core / Bootstrap** | Khởi động app, dependency injection, logger, config, lifecycle |
| 2 | **Instance Discovery** | Scan LD process, scan window, scan ADB, map instance, auto-refresh |
| 3 | **Registry / State** | Danh sách instance, trạng thái, event update |
| 4 | **Input Engine** | ADB persistent session, route theo instanceId, coordinate mapping |
| 5 | **Capture Engine** | DXGI capture + PrintWindow fallback, frame pipeline, ring buffer |
| 6 | **Host UI** | Danh sách LD, preview, log, test input, metrics |
| 7 | **Command Server** | WebSocket server, message routing, auth, binary frame channel |
| 8 | **Watchdog** | Health check, auto-recovery, module restart |
| 9 | **Diagnostics** | Log, metrics, FPS, dropped frame, ADB status, performance monitor |

---

## THỨ TỰ LÀM TỐI ƯU NHẤT

```
Phase 0: Chốt kiến trúc & Setup project
    |
Phase 1: Instance Discovery (+ auto-refresh + port-based mapping)
    |
Phase 2: Registry + State Manager
    |
Phase 3: ADB Input Engine + Coordinate Mapper (persistent session)
    |
Phase 4: Capture Engine + Frame Pipeline (DXGI + PrintWindow fallback)
    |
Phase 5: Preview UI Host (WPF/WinUI + dirty rect rendering)
    |
Phase 6: Local Stream Mock
    |
Phase 7: Command Server (WebSocket)
    |
Phase 8: Error Recovery & Watchdog
    |
Phase 9: Performance Tuning
```

**Lý do thứ tự này:**

1. Nếu chưa map đúng từng LD thì mọi thứ sau đều vô nghĩa
2. Phải control đúng rồi mới tính chuyện stream đẹp
3. Phải preview ổn rồi mới làm client
4. Watchdog và tuning luôn đi sau cùng khi core đã ổn

---

## MỐC MILESTONE RÕ RÀNG

### Milestone 1 -- Host quản lý LD

Làm xong khi:

- Host thấy tất cả LD
- Biết cái nào là LD nào
- Map được ADB serial chính xác (xác minh chéo port + PID)
- Auto-refresh danh sách

### Milestone 2 -- Host điều khiển chuẩn

Làm xong khi:

- Chọn LD1 tap đúng LD1
- Không click nhầm LD2
- Persistent ADB session hoạt động ổn định
- Coordinate mapping chính xác

### Milestone 3 -- Host xem được từng LD

Làm xong khi:

- Preview từng LD riêng (DXGI capture)
- Chọn 1 LD active -> fps cao hơn
- Fallback PrintWindow khi minimize
- UI host hiển thị đầy đủ thông tin

### Milestone 4 -- Host sẵn sàng nối client

Làm xong khi:

- Có WebSocket command server
- Có local stream pipeline
- Có mapper tọa độ hoạt động từ client resolution
- Watchdog bảo vệ mọi module

---

## RỦI RO CẦN CHẶN TỪ ĐẦU

### 1. Sai mapping LD <-> ADB

- **Giải pháp:** Xác minh chéo bằng port forwarding (`5555 + index*2`) + PID, không chỉ dựa vào title

### 2. Capture window lỗi khi LD minimize

- **Giải pháp:** DXGI chính + PrintWindow fallback. Nếu cả 2 fail -> đánh dấu `capture_unavailable`

### 3. Tọa độ lệch

- **Giải pháp:** Chuẩn hóa coordinate system ngay từ Phase 3. Test kỹ với nhiều resolution

### 4. Queue frame quá dài

- **Giải pháp:** Ring buffer (3-5 frames), drop frame cũ aggressive, ưu tiên frame mới nhất

### 5. ADB bị treo

- **Giải pháp:** Timeout cứng 3s + retry ngắn + persistent session auto-reconnect + log rõ

### 6. Memory leak theo thời gian

- **Giải pháp:** Object pooling cho FramePacket, explicit dispose, periodic GC monitoring

---

## BẢN PHÂN VIỆC CỰC GỌN

Nếu coi như 1 người làm, thì chia thành 5 task lớn:

| Task | Nội dung | Phases liên quan |
|------|----------|-----------------|
| **Task A** -- Quản lý instance | Scan LD, scan ADB, map instance, auto-refresh, registry | Phase 1, 2 |
| **Task B** -- Điều khiển instance | Persistent ADB session, tap/swipe/key, route đúng serial, coordinate mapping | Phase 3 |
| **Task C** -- Lấy hình instance | DXGI capture, PrintWindow fallback, frame pipeline, ring buffer | Phase 4 |
| **Task D** -- Giao diện host | Danh sách LD, preview, log, test input, metrics UI | Phase 5 |
| **Task E** -- Chuẩn bị cho client | Local stream mock, WebSocket server, protocol, watchdog | Phase 6, 7, 8 |

---

## KẾT LUẬN

Host PC xây dựng theo 4 tầng:

| Tầng | Nội dung |
|------|----------|
| **Tầng 1** | Discovery + Registry |
| **Tầng 2** | Capture (DXGI) + Input (ADB persistent) |
| **Tầng 3** | Preview UI + Diagnostics |
| **Tầng 4** | Command Server (WebSocket) + Stream pipeline + Watchdog |

Thứ tự tốt nhất:

```
Discovery -> Registry -> ADB Input + Coord Mapper -> DXGI Capture + Pipeline
-> Preview UI -> Stream Mock -> WebSocket Server -> Watchdog -> Optimization
```

---

### Phase 1 -- Multi-User Focus Sync & Performance Optimization (Hoàn thành 06/04/2026)

**Mục tiêu:** Giải quyết triệt để xung đột khi nhiều người cùng điều khiển các máy LD khác nhau và tối ưu hóa tài nguyên phần cứng.

- **Cơ chế Focus Sync mới:** Server đóng vai trò là "Bộ não" quản lý trạng thái của mọi Client Dashboard.
- **Bảng phân phối FPS (FPS Map):** Thay vì gửi lệnh đơn lẻ, Server gửi bản đồ FPS Map (`sync_fps`) tới Host PC để ra lệnh cụ thể:
  - **60 FPS:** Áp dụng khi có ít nhất 1 người đang Zoom vào máy đó.
  - **5 FPS (Lưới):** Áp dụng khi không ai Zoom nhưng có ít nhất 1 người đang nhìn màn hình Lưới (Grid).
  - **0 FPS (Nghỉ):** Áp dụng khi hoàn toàn không có ai đang nhìn máy đó (Tiết kiệm CPU/Băng thông cực cực đại).
- **Tính năng bổ sung:** Hiển thị chỉ số FPS thực tế (Active FPS Badge) trên cả Grid và Immersive Screen cho Dashboard.
- **Tính ổn định:** Chuẩn hóa Case-Insensitive Global ID (PC-Name_Index) để tránh lỗi so sánh giữa các nền tảng khác nhau.

---
## GHI CHÚ

- **Ngày cập nhật cuối:** 2026-04-06
- **Trạng thái:** Ổn định, hỗ trợ đa người dùng (Multi-User Concurrent)
- **Tech stack:** C# (.NET 8) + Node.js (Prisma/WS) + Vanilla JS (Web Dashboard)
- **Capture & Streaming:** GDI Capture + Frame Binary Header (32-byte ID) + WebSocket Relay
