# Báo cáo Kiểm thử E2E Toàn Hệ Thống (20 Flows / 40 Use Cases) — AncientBook

> **Phạm vi kiểm thử:** Thực thi kiểm thử End-to-End trực tiếp trên Backend (`http://localhost:5036/api`), kiểm tra build Frontend (`tsc -b && vite build`), và đối chiếu phân quyền Route trong `App.tsx` dựa theo tài liệu [e2e_flows_40_usecases.md](file:///C:/Users/USER/.gemini/antigravity/brain/d82e09b9-6c12-446d-8ec6-a65c9993cf82/e2e_flows_40_usecases.md).  
> **Trạng thái sửa code:** Chưa sửa code (chỉ liệt kê lỗi theo yêu cầu).

---

## 1. Tóm tắt kết quả chạy thử

- **Frontend Build (`npm run build`):** PASS (0 lỗi TypeScript, build Vite thành công trong 2.13s).
- **Luồng nghiệp vụ cốt lõi (Happy Path & Validation):** Các luồng xương sống (Đăng ký/Đăng nhập, Danh mục/Sách, Mua sách COD & Online, Dùng/Hoàn F-Point, Hủy đơn UC28, Hoàn hàng UC29→UC30→UC36→UC37, Đóng gói UC35, Điều phối UC36, Giao nhận UC37, Nhập kho UC31-33, Cảnh báo tồn UC34, Live Chat UC38-39, Thăng hạng UC40, Khóa đồng thời Flow 19) đều **hoạt động thông suốt**.
- **Tổng số lỗi / cảnh báo phát hiện:** **10 vấn đề** (3 Nghiêm trọng - Bảo mật/IDOR, 5 Trung bình - Phân quyền & Audit Log, 2 Nhẹ/Cảnh báo).

---

## 2. Danh sách chi tiết các lỗi phát hiện

### 🔴 Mức độ Nghiêm trọng (Critical — Bảo mật & IDOR)

#### BUG-01: `CartController` không có `[Authorize]` và không kiểm tra quyền sở hữu (IDOR)
- **Liên quan:** Flow 5, Flow 8 (UC21 - Mua sách qua Giỏ hàng)
- **Vị trí:** [CartController.cs](file:///C:/Users/USER/OneDrive/Desktop/dotnet-project/backend/AncientBook.API/Controllers/CartController.cs#L8-L45)
- **Kết quả thực tế khi test:**
  - Gọi `GET /api/cart/16` **không cần Token** → trả về `200 OK` kèm toàn bộ giỏ hàng của `member_an`.
  - Dùng Token của `member_binh` gọi `GET /api/cart/16` → trả về `200 OK` (đọc trộm được giỏ hàng của `member_an`). Tương tự với `POST /api/cart/items`, `PUT`, `DELETE` đều có thể thao tác trên giỏ hàng người khác.
- **Kỳ vọng:** Phải gắn `[Authorize(Roles = "Member")]` và lấy `userId` từ JWT Claims (hoặc kiểm tra `userId == currentUserId`).

#### BUG-02: Nhóm API Kho & Nhà cung cấp (`InventoryController`, `SuppliersController`, `PurchaseOrdersController`) thiếu `[Authorize]`
- **Liên quan:** Flow 11, Flow 12 (UC31, UC32, UC33, UC34)
- **Vị trí:**
  - [InventoryController.cs](file:///C:/Users/USER/OneDrive/Desktop/dotnet-project/backend/AncientBook.API/Controllers/InventoryController.cs#L9-L30)
  - [SuppliersController.cs](file:///C:/Users/USER/OneDrive/Desktop/dotnet-project/backend/AncientBook.API/Controllers/SuppliersController.cs#L9-L30)
  - [PurchaseOrdersController.cs](file:///C:/Users/USER/OneDrive/Desktop/dotnet-project/backend/AncientBook.API/Controllers/PurchaseOrdersController.cs#L10-L30)
- **Kết quả thực tế khi test:**
  - `GET /api/Inventory/stocks` (không Token) → `200 OK`
  - `POST /api/Inventory/alerts/scan` (không Token) → `200 OK`
  - `GET /api/Suppliers` (không Token) → `200 OK`
  - `POST /api/Suppliers` (không Token) → `201 Created` (người ngoài tạo được NCC!)
  - `GET /api/PurchaseOrders` (không Token) → `200 OK`
- **Kỳ vọng:** Toàn bộ 3 controller này phải được bảo vệ bằng `[Authorize(Roles = "Staff,Admin")]` (hoặc `Staff`) theo đúng Tiền điều kiện của UC31–UC34.

---

### 🟠 Mức độ Trung bình (Major — Phân quyền Role, Audit Log & Dữ liệu)

#### BUG-03: Vai trò `Admin` bị chặn `403 Forbidden` khi truy cập Hoàn hàng (UC30)
- **Liên quan:** Flow 10 (UC30 - Tiếp nhận & xét duyệt yêu cầu hoàn hàng)
- **Vị trí:**
  - [RefundController.cs](file:///C:/Users/USER/OneDrive/Desktop/dotnet-project/backend/AncientBook.API/Controllers/RefundController.cs#L82) (`[Authorize(Roles = "Staff")]`)
  - [OrdersController.cs](file:///C:/Users/USER/OneDrive/Desktop/dotnet-project/backend/AncientBook.API/Controllers/OrdersController.cs) (`ApproveReturnOrderAsync` dùng `[Authorize(Roles = "Staff")]`)
- **Kết quả thực tế khi test:** Tài khoản `superadmin` (Role `Admin`) gọi `GET /api/Refund` và `PUT /api/Order/{id}/approve-refund` đều bị trả về **`403 Forbidden`**.
- **Kỳ vọng:** Đặc tả UC30 quy định tác nhân là `Staff, Admin`. Cần mở cho `Roles = "Staff,Admin"`.

#### BUG-04: Vai trò `Admin` bị chặn `403 Forbidden` ở Live Chat CSKH (UC39) — Không thực hiện được quyền Giám sát / Chiếm quyền
- **Liên quan:** Flow 16 (UC39 - Nhân viên tiếp nhận & phản hồi Live Chat, EP2 / A5 / BR04)
- **Vị trí:** [StaffChatController.cs](file:///C:/Users/USER/OneDrive/Desktop/dotnet-project/backend/AncientBook.API/Controllers/StaffChatController.cs#L15) (`[Authorize(Roles = "Staff")]`)
- **Kết quả thực tế khi test:**
  - Tài khoản `superadmin` gọi `GET /api/staff/chat/queue` → bị **`403 Forbidden`**.
  - Ngoài ra trong `StaffChatController` chưa có endpoint riêng cho chức năng **Admin chiếm quyền phiên (Takeover)** như mô tả tại nhánh A5 / BR04 của UC39.
- **Kỳ vọng:** Cho phép `Roles = "Staff,Admin"` truy cập hàng đợi/phiên chat và bổ sung quyền Takeover cho `Admin` (hoặc đồng bộ lại UC39 nếu chỉ dành cho `Staff`).

#### BUG-05: Frontend `App.tsx` chặn `Admin` truy cập các màn hình vận hành (`/admin/books`, `/admin/warehouse`, `/admin/orders`, `/admin/refunds`, `/admin/shippers`, `/staff/packing`, `/staff/chat`)
- **Liên quan:** Flow 3, Flow 10, Flow 11, Flow 13, Flow 16
- **Vị trí:** [App.tsx](file:///C:/Users/USER/OneDrive/Desktop/dotnet-project/frontend/src/App.tsx#L102-L115)
- **Mô tả:** Nhóm route từ dòng 102–115 đặt tên path `/admin/...` nhưng lại bọc trong `<ProtectedRoute allowedRoles={['Staff']} />` (thiếu `'Admin'`), khiến `Admin` đăng nhập vào sẽ bị đá ra nếu truy cập các đường dẫn `/admin/books`, `/admin/orders`, `/admin/refunds`, `/admin/warehouse`, `/admin/shippers`.

#### BUG-06: Duyệt phiếu nhập kho (UC33) chưa ghi bản ghi vào bảng `AuditLogs`
- **Liên quan:** Flow 11, Flow 17 (UC33 - BR03)
- **Vị trí:** [PurchaseOrderService.cs](file:///C:/Users/USER/OneDrive/Desktop/dotnet-project/backend/AncientBook.Application/Services/PurchaseOrderService.cs) (`ApprovePurchaseOrderAsync`)
- **Kết quả thực tế khi test:** Sau khi duyệt phiếu nhập kho thành công (`POST /api/PurchaseOrders/{id}/approve`), tồn kho tăng đúng và bảng `StockMovements` có ghi nhận, nhưng truy vấn `GET /api/admin/audit-logs` **không có bất kỳ log nào** cho hành động duyệt phiếu nhập kho (trái với UC33 BR03: *"Duyệt phiếu nhập & Tăng tồn kho: BẮT BUỘC ghi vào Audit Log"*).

#### BUG-07: Các tài khoản Member được seed sẵn không có Hạng thành viên mặc định (`membershipTierName = null`)
- **Liên quan:** Flow 15 (UC40 - BR01)
- **Vị trí:** [DatabaseSeeder.cs](file:///C:/Users/USER/OneDrive/Desktop/dotnet-project/backend/AncientBook.Infrastructure/Persistence/DatabaseSeeder.cs#L233-L298)
- **Kết quả thực tế khi test:** Tài khoản đăng ký mới qua `POST /api/Auth/register` được gán sẵn hạng `Đồng`, nhưng tài khoản seed như `member_giang` khi đăng nhập trả về `"membershipTierName": null` (chưa được gán `MembershipTierId` của hạng Đồng khi seed).

---

### 🟡 Mức độ Nhẹ / Cảnh báo (Minor / Warning)

#### WARN-08: Token JWT cũ vẫn dùng được (`200 OK`) ngay sau khi người dùng tự Đổi mật khẩu (UC05)
- **Liên quan:** Flow 1 (1.5 — Đổi mật khẩu khi đang đăng nhập → buộc đăng nhập lại)
- **Kết quả thực tế khi test:** Sau khi `POST /api/User/change-password` thành công (`200 OK`), dùng lại `accessToken` cũ gọi `GET /api/User/profile` vẫn trả về **`200 OK`** (trong khi khi Admin khóa tài khoản ở UC06 thì token cũ bị chặn `401` ngay lập tức).
- **Kỳ vọng:** Nên tăng `TokenVersion` khi đổi mật khẩu để vô hiệu hóa các `accessToken` cũ theo đúng Flow 1.5.

#### WARN-09: Hủy đơn hàng (UC28) chỉ ghi `AuditLogs` khi đơn có hoàn điểm F-Point, chưa ghi log `OrderCancelled` cho đơn 0 điểm
- **Liên quan:** Flow 9, Flow 17 (UC28 - BR03)
- **Kết quả thực tế khi test:** Khi hủy đơn có dùng điểm F-Point, `AuditLogs` ghi nhận `RedeemedPointsRefunded`. Khi hủy đơn không dùng điểm (`pointsUsed = 0`), hệ thống chỉ ghi vào `OrderStatusHistories` mà không có bản ghi `OrderCancelled` trong `AuditLogs`.

#### WARN-10: `POST /api/Checkout` âm thầm ghi đè `request.UserId` thay vì từ chối nếu client truyền `userId` giả mạo
- **Liên quan:** Flow 5, Flow 6 ([CheckoutControllers.cs](file:///C:/Users/USER/OneDrive/Desktop/dotnet-project/backend/AncientBook.API/Controllers/CheckoutControllers.cs#L34-L41))
- **Kết quả thực tế khi test:** Khi `member_binh` gửi `{ "userId": 16 (của member_an), ... }`, API không báo lỗi `403` mà ghi đè `request.UserId = currentUserId` rồi tạo đơn cho `member_binh` (`200 OK`). Dù không gây lỗ hổng đặt hộ người khác, nên bỏ hẳn field `userId` khỏi `CreateCheckoutRequest` (hoặc kiểm tra mismatch) để tránh gây nhầm lẫn ở API contract.

---

## 3. Các Flow đã Test PASS hoàn toàn

- **Flow 1 (UC01–05):** Đăng ký, chặn trùng email/username, chặn sai mật khẩu, chặn tài khoản bị khóa, cập nhật hồ sơ, đổi mật khẩu & đăng nhập lại, đăng xuất.
- **Flow 2 (UC06–09):** AdminUsers RBAC (`403` cho Member/Staff), khóa tài khoản chặn JWT ngay (`401`), SystemSettings (`Staff` chỉ GET `200`, PUT bị `403`, từ chối tỉ lệ điểm sai `400`), AuditLog RBAC, Reports Dashboard & Export PDF.
- **Flow 3 & 4 (UC10–16):** Tạo/Xóa Thể loại & NXB (chặn xóa khi đang có sách), Tạo sách, Tìm kiếm sách, Wishlist (chặn Guest, CRUD Member), chặn Review khi chưa mua đơn Completed.
- **Flow 6, 7, 8, 9, 10:** Checkout vượt tồn bị chặn; E-Book Checkout & chặn Refund trên E-Book; Hủy đơn Pending hoàn kho + hoàn 100% F-Point; Chặn hủy đơn đã đóng gói (`Prepared`); Hoàn hàng đủ vòng đời `ReturnRequested` → `ReturnApproved` → `Returned`.
- **Flow 11, 12, 13, 15, 16 (Staff), 19:** Tạo NCC, chặn trùng MST, chặn lập PO cho NCC Inactive, Draft PO không đổi tồn, duyệt PO nhập thiếu cộng đúng số thực nhận & chặn duyệt lần 2, Quét cảnh báo tồn kho, UC35 Báo sự cố & Đóng gói, UC36 Gán/Hủy gán Shipper, UC37 Giao thất bại hoàn kho & Giao thành công kiểm đúng số tiền COD, UC40 Tự động lên hạng `Đồng` → `Bạc` khi đạt >2M + ghi Audit Log `AUTO_UPGRADE_TIER`, Race Condition `CancelOrder` vs `ConfirmPacking` (1 thắng, 1 bị chặn `400`).

---

## 4. Lỗi phát hiện khi Kiểm thử Giao diện Thực tế trên Trình duyệt (`http://localhost:5173`)

> Kiểm thử trực tiếp qua trình duyệt ở các luồng **Guest, Member, Staff, Admin và Shipper Portal**.

### 🔴 Mức độ Nghiêm trọng (Critical — Hỏng màn hình / Không thao tác được)

#### UI-01: Trang `/staff/chat` (UC39 - Live Chat CSKH) bị trắng vùng nội dung chính
- **Luồng:** Flow 16 (UC39)
- **Hiện tượng:** Khi đăng nhập `staff_khoa` và vào `/staff/chat`, trang chỉ hiển thị mỗi `<aside>` Sidebar bên trái; **toàn bộ bảng điều khiển Live Chat 3 cột (`<main>`) hoàn toàn trống rỗng** (`innerHTML` rỗng), dù các API `/api/staff/chat/queue` và `/hubs/chat/negotiate` đều trả `200 OK`.

#### UI-02: Trình đọc E-Book (`/reader/:bookId` - UC18) vỡ layout nghiêm trọng & hiển thị sai nội dung sách
- **Luồng:** Flow 8 (UC18, UC19)
- **Hiện tượng:**
  1. Thanh toolbar nổi phía dưới quá lớn: dropdown chọn giọng đọc (`"Nữ - Tiếng Việt (Hoài My)"`) bị rớt xuống 4 dòng, nút Play TTS bị bóp méo theo chiều dọc.
  2. Phần bên phải của thanh toolbar **đè che khuất hoàn toàn** ô nhập câu hỏi `"Hỏi AI bất kỳ điều gì về cuốn sách..."` và nút `"Gửi"` của Copilot.
  3. Khi mở Copilot ở chế độ xem `"Đôi"`, vùng đọc sách bị ép quá hẹp (chỉ hiển thị ~2 từ/dòng).
  4. Font tiêu đề in hoa bị lỗi tách dấu tiếng Việt (ví dụ: `"PHẦN I"`, `"ĐẦU"`, `"KIỀU"`).
  5. **Sai dữ liệu sách:** Bấm `"Đọc Sách Online"` ở cuốn **"Nhà Giả Kim" (Paulo Coelho)** tại `/my-library` lại mở `/reader/23` hiển thị nội dung **"Truyện Kiều (Đoạn Trường Tân Thanh) — Nguyễn Du"**.

#### UI-03: Nút `"Lập phiếu nhập bổ sung"` tại Cảnh báo tồn kho (`/staff/warehouse` - UC34) bị liệt
- **Luồng:** Flow 12 (UC34 → UC32)
- **Hiện tượng:** Tại bảng `Cảnh báo tồn kho` của `/staff/warehouse`, bấm nút **`Lập phiếu nhập bổ sung`** không có bất kỳ phản hồi nào (không mở modal lập phiếu, không chuyển tab, không gọi API).

#### UI-04: Modal `"Xác nhận đăng xuất"` trên Shipper Portal (`/shipper/orders` - UC37) bị che khuất hoàn toàn
- **Luồng:** Flow 1 (UC04) & Flow 13 (UC37)
- **Hiện tượng:** Trên `/shipper/orders`, mở modal `Tài khoản Shipper` rồi bấm `Đăng xuất` -> hộp thoại `Xác nhận đăng xuất` bị render với `z-index` thấp hơn, **nằm chìm bên dưới** modal `Tài khoản Shipper`, khiến các nút xác nhận bị che (`occluded`) không thể bấm được cho tới khi tự tay đóng modal Tài khoản bằng nút `X`.

---

### 🟠 Mức độ Trung bình (Major — Vỡ Layout, Sai số liệu, Trùng Modal, Console/Network Error)

#### UI-05: Header bị vỡ khi Member đăng nhập & xuất hiện thanh cuộn ngang (`1280x800`)
- **Luồng:** Flow 1, Flow 4 (UC02, UC10)
- **Hiện tượng:** Sau khi đăng nhập `member_an`, thanh header có thêm nút `Yêu thích`, `Giỏ hàng`, tên người dùng khiến **ô tìm kiếm bị co hẹp gần như 0px** (chỉ thấy icon kính lúp) và toàn trang xuất hiện thanh cuộn ngang.

#### UI-06: Sidebar của Staff Portal bị xếp chồng dọc phía trên nội dung chính (`1440x900`)
- **Luồng:** Flow 3, 11, 13
- **Hiện tượng:** Khi đăng nhập `staff_khoa` ở độ phân giải `1440x900`, thẻ `<aside>` Sidebar không nằm cột trái mà xếp chồng dọc phía trên `<main>` (`height ~408px`), đẩy nội dung làm việc xuống dưới.

#### UI-07: Bong bóng Live Chat nổi đè lên nút `"Hủy đơn"` và badge trạng thái đơn hàng
- **Luồng:** Flow 9, Flow 14, Flow 16 (UC25, UC26, UC28, UC38)
- **Hiện tượng:** Widget bong bóng Live Chat cố định ở góc dưới bên phải che đè lên badge trạng thái trên thẻ đơn ở `/order-history` và che đè lên nút `"Hủy đơn"` ở `/order-history/:id`.

#### UI-08: Tab `"Hoàn thành"` ở `/order-history` gộp cả đơn `"Thất bại"` / Đã hủy
- **Luồng:** Flow 9, Flow 14 (UC26, UC28)
- **Hiện tượng:** Các đơn có trạng thái `"Thất bại"` (`OrderStatus.Failed`) và đơn vừa hủy (`#1031`) bị liệt kê chung vào tab **`Hoàn thành`** (khiến bộ đếm tab `"Hoàn thành"` tăng lên sau khi hủy đơn), gây nhầm lẫn cho khách hàng.

#### UI-09: Số liệu thống kê Phiếu nhập kho ở `/staff/warehouse` sai lệch với danh sách thực tế
- **Luồng:** Flow 11 (UC32, UC33)
- **Hiện tượng:** Thẻ KPI tổng quan hiển thị **`0 phiếu đang chờ duyệt`**, trong khi bảng Phiếu nhập kho bên dưới vẫn có nhiều phiếu ở trạng thái **`Chờ duyệt`** (`SEED-WH-V1-025`, `024`, `023`, `022`). Ngoài ra cột thông tin duyệt hiển thị raw user ID (`Duyệt bởi: 6`) thay vì tên nhân viên.

#### UI-10: Bấm `"Chi tiết"` đơn hàng ở `/admin/orders` (`/staff/orders`) render 2 modal trùng lặp chồng lên nhau
- **Luồng:** Flow 13, Flow 14 (UC25, UC36)
- **Hiện tượng:** Khi bấm `Chi tiết` trên đơn `#44`, DOM render **2 node modal chi tiết chồng lên nhau** (thiếu `role="dialog"`), làm modal bên dưới bị che khuất.

#### UI-11: Lỗi Console SignalR WebSocket disconnect lặp lại trên các trang Member
- **Luồng:** Flow 14, Flow 16 (UC38)
- **Hiện tượng:** Console ghi nhận lỗi trên `/order-history/1031` và `/profile`:  
  `Error: Connection disconnected with error 'Error: Server returned an error on close: Connection closed with an error.'`

#### UI-12: Nhiều ảnh bìa sách seed dùng URL ngoài bị lỗi `404` / `ERR_BLOCKED_BY_ORB`
- **Luồng:** Flow 2, Flow 3, Flow 4, Flow 14 (UC09, UC10, UC11, UC16, UC19)
- **Hiện tượng:** Các URL ảnh `https://example.com/cover.jpg`, `https://salt.tikicdn.com/ts/product/...`, `https://nhasachphuongnam.com/images/detailed/181/81yvSg0d7AL._AC_SL1500_.jpg` bị lỗi tải (`404` hoặc `net::ERR_BLOCKED_BY_ORB`), làm vỡ/trống ảnh bìa trên Home, `/my-library`, `/order-history`, `/staff/books` và `/admin/reports`.

---

### 🟡 Mức độ Nhẹ / Nhất quán giao diện (Minor)

#### UI-13: Chưa Việt hóa đồng bộ và đặt tên Sidebar/Route gây nhầm lẫn giữa Staff và Admin
- **Hiện tượng:**
  - Trên `/admin/refunds` (`/staff/refunds`), một số trạng thái vẫn hiển thị tiếng Anh `"Completed"` xen lẫn `"Hoàn trả thành công"`, và phương thức gửi hàng hiển thị raw value `"pickup"`.
  - Sidebar của Staff có mục dẫn sang `/admin/orders`, `/admin/refunds` và hiển thị subtitle `"Admin Book Management"`, `"Admin Order Management"` dù tài khoản `Admin` thực tế bị chặn ở các route này; đồng thời Sidebar Staff vẫn hiển thị mục `Thống kê & Báo cáo` và `Quản lý cài đặt`.
  - `/staff/warehouse` gộp Cảnh báo tồn kho và Lịch sử biến động kho vào 1 tab (tổng 3 tab thay vì 4 tab).
  - `/staff/packing` chỉ có nút In phiếu lấy hàng theo đợt ở màn hình ngoài, bên trong modal chi tiết đơn chưa có nút In phiếu đóng gói/vận đơn (UC35 EP2).
  - `/cart` và `/checkout` format tiền dùng dấu phẩy (`260,000 đ`) trong khi các trang khác dùng dấu chấm (`130.000 đ`).
  - Truy cập trực tiếp URL `/checkout` khi không bấm từ nút `"Tiến hành đặt mua"` của `/cart` sẽ tự chuyển hướng ngược về `/cart`.
  - `/membership` không có nút mở modal quy tắc tích/tiêu điểm (chỉ có trên `/f-point`); `/profile` thiếu 2 link điều hướng phụ (`Danh mục thể loại`, `Nhà xuất bản`) trên sub-nav; `/books/:id` xếp 1 cột dọc ở `1280px`.
  - `Network net::ERR_ABORTED` xuất hiện nhẹ khi chuyển trang nhanh ở `PUT/DELETE /api/wishlist/28` và `POST /api/chat/sessions/1/mark-read`.
