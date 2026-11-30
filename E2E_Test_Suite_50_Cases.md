# Bộ 50 Kịch Bản E2E Test Toàn Hệ Thống — AncientBook

- **URL Frontend:** `http://localhost:5173`
- **URL Backend API:** `http://localhost:5036`
- **Tài khoản seed mặc định** (mật khẩu chung: `Password@123`):
  - **SuperAdmin / Admin:** `superadmin`, `admin_hoang`
  - **Staff:** `staff_khoa`, `staff_ngoc`
  - **Shipper:** `shipper_duy`, `shipper_bao`
  - **Member:** `member_an`, `member_binh`, `member_giang`

---

## Nhóm 1: Xác thực, Phiên đăng nhập & Hồ sơ cá nhân (E2E-01 → E2E-07)

| Mã | Tên kịch bản | Vai trò | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **E2E-01** | Đăng ký tài khoản mới thành công | Guest | 1. Mở `/register`.<br>2. Nhập username, email, họ tên, SĐT, mật khẩu hợp lệ.<br>3. Bấm Đăng ký. | Tạo tài khoản `Member`, tự cấp hạng mặc định `Đồng`, chuyển hướng đúng và có thể đăng nhập ngay. |
| **E2E-02** | Đăng ký trùng username / email | Guest | 1. Mở `/register`.<br>2. Nhập `member_an` hoặc email đã tồn tại.<br>3. Submit form. | Hệ thống chặn và hiển thị thông báo lỗi rõ ràng, không tạo bản ghi trùng. |
| **E2E-03** | Đăng nhập đa vai trò & điều hướng đúng Portal | Guest → 4 Role | 1. Đăng nhập lần lượt `member_an`, `staff_khoa`, `admin_hoang`, `shipper_duy` tại `/login`. | `Member` → `/`; `Staff` → `/staff/books`; `Admin` → `/admin/reports`; `Shipper` → `/shipper/orders`. |
| **E2E-04** | Navbar ở các trang Auth không hiển thị trạng thái đã đăng nhập | Member / Staff | 1. Đăng nhập `member_an`.<br>2. Truy cập `/login`, `/register`, `/forgot-password`, `/reset-password`. | Header chỉ hiển thị `"Tài khoản"` (ẩn Giỏ hàng, Yêu thích, tên/avatar user) và dropdown chỉ có `Đăng nhập` / `Đăng ký`. |
| **E2E-05** | Quên mật khẩu & xác thực token đặt lại mật khẩu | Guest | 1. Mở `/forgot-password`, nhập email hợp lệ.<br>2. Mở `/reset-password?token=invalid`. | Gửi yêu cầu quên mật khẩu thành công; link token sai/hết hạn báo lỗi và không cho đặt mật khẩu mới. |
| **E2E-06** | Đổi mật khẩu vô hiệu hóa JWT cũ (`TokenVersion`) | Member | 1. Đăng nhập `member_binh`, lưu JWT cũ.<br>2. Vào `/profile` đổi mật khẩu.<br>3. Gọi API protected bằng JWT cũ. | Đổi mật khẩu thành công; JWT cũ bị middleware từ chối (`401 Unauthorized`). |
| **E2E-07** | Cập nhật hồ sơ & sổ địa chỉ giao hàng | Member | 1. Vào `/profile` với `member_an`.<br>2. Sửa họ tên, thêm/chọn địa chỉ mặc định (tỉnh/xã).<br>3. Reload trang. | Thông tin mới và địa chỉ mặc định được lưu và hiển thị lại chính xác sau F5. |

---

## Nhóm 2: Storefront, Tìm kiếm & Yêu thích (E2E-08 → E2E-12)

| Mã | Tên kịch bản | Vai trò | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **E2E-08** | Trang chủ & tải ảnh bìa sách nội bộ | Guest | 1. Mở `/` ở `1280x800`.<br>2. Kiểm tra danh sách sách, banner, ảnh bìa. | Toàn bộ ảnh bìa `/covers/cover-*.svg` tải `200 OK`, không có lỗi `404` / `ERR_BLOCKED_BY_ORB`. |
| **E2E-09** | Tìm kiếm tiếng Việt có dấu/không dấu & lọc nâng cao | Guest | 1. Nhập từ khóa không dấu (vd: `truyen kieu`) trên Header.<br>2. Lọc theo danh mục, khoảng giá, sắp xếp, phân trang. | Trả về đúng đầu sách khớp từ khóa và bộ lọc; phân trang hoạt động chính xác. |
| **E2E-10** | Chi tiết sách đa định dạng (Mua bản in / Mua E-Book / Thuê) | Guest | 1. Mở `/books/:id` của sách có đủ 3 hình thức.<br>2. Chuyển tab định dạng và xem thư viện ảnh gallery. | Hiển thị đúng giá từng định dạng, tình trạng tồn kho, mô tả và đánh giá đã duyệt. |
| **E2E-11** | Thêm / Xóa sách Yêu thích (Wishlist) | Member | 1. Đăng nhập `member_an`.<br>2. Bấm icon Tim tại Home hoặc `/books/:id`.<br>3. Mở `/wishlist` và bỏ tim. | Badge Yêu thích cập nhật; `/wishlist` hiển thị đúng sách đã thêm và biến mất khi bỏ tim. |
| **E2E-12** | Guest bấm Yêu thích hoặc Mua ngay | Guest | 1. Khi chưa đăng nhập, bấm Tim trên thẻ sách ở `/` hoặc Mua ngay.<br>2. Bấm nút `Đăng nhập` trong modal nhắc đăng nhập. | Mở modal `"Đăng nhập để lưu sách yêu thích"`, bấm `Đăng nhập` điều hướng sang `/login` kèm `state.from`. |

---

## Nhóm 3: Giỏ hàng, Thanh toán & Cổng thanh toán (E2E-13 → E2E-18)

| Mã | Tên kịch bản | Vai trò | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **E2E-13** | Thêm sách vào giỏ, tăng/giảm số lượng, đổi gói thuê | Member | 1. Vào `/books/:id`, thêm sách bản in và sách thuê.<br>2. Vào `/cart`, tăng số lượng, đổi thời hạn thuê (Tuần/Tháng/Năm). | Tổng tiền cập nhật tức thì theo định dạng `vi-VN` (`130.000 đ`), dữ liệu đồng bộ khi reload. |
| **E2E-14** | Truy cập trực tiếp URL `/checkout` khi giỏ có sản phẩm chọn | Member | 1. Chọn ít nhất 1 sản phẩm ở `/cart`.<br>2. Nhập trực tiếp `/checkout` lên thanh địa chỉ (hoặc F5). | Trang `/checkout` tự tải sản phẩm đã chọn từ giỏ thay vì đá ngược về `/cart`. |
| **E2E-15** | Đặt hàng sách vật lý thanh toán COD | Member | 1. Từ `/cart` → `/checkout`.<br>2. Chọn địa chỉ giao hàng, chọn COD, bấm Đặt hàng. | Tạo đơn thành công (`Pending`/`Confirmed`), trừ tồn kho tương ứng, xóa item khỏi giỏ. |
| **E2E-16** | Đặt hàng chỉ có E-Book / Thuê đọc (ẩn COD, phí ship 0đ) | Member | 1. Chỉ chọn sản phẩm E-Book/Thuê → `/checkout`.<br>2. Kiểm tra phương thức thanh toán & phí vận chuyển. | Phí ship = `0 đ`, tùy chọn COD bị ẩn, chỉ hiển thị MoMo / SePay. |
| **E2E-17** | Thanh toán SePay QR & mô phỏng xác nhận chuyển khoản | Member | 1. Đặt đơn chọn `SePay`.<br>2. Tại `/sepay-payment`, kiểm tra mã QR, nội dung CK, số tiền. | Hiển thị đúng QR và thông tin đơn; sau khi thanh toán xác nhận, đơn cập nhật `IsPaid = true`. |
| **E2E-18** | Áp dụng & xác thực F-Points khi Checkout | Member | 1. Tại `/checkout`, bật dùng F-Points.<br>2. Nhập số điểm vượt quá số dư hoặc bấm gợi ý/tối đa. | Hệ thống validate không cho dùng quá giới hạn; tiền giảm giá và tổng cuối tính đúng. |

---

## Nhóm 4: Tủ sách cá nhân, E-Book Reader, TTS & AI Copilot (E2E-19 → E2E-24)

| Mã | Tên kịch bản | Vai trò | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **E2E-19** | Tủ sách `/my-library` lọc & tìm kiếm | Member | 1. Vào `/my-library`.<br>2. Lọc theo tab `Tất cả`, `Đang đọc`, `Sở hữu vĩnh viễn`, `Đang thuê` và tìm kiếm. | Hiển thị đúng sách đã mua/thuê, tiến độ đọc, ảnh bìa và trạng thái hạn thuê. |
| **E2E-20** | Gia hạn gói thuê E-Book từ `/my-library` | Member | 1. Bấm gia hạn trên sách đang thuê/hết hạn.<br>2. Chọn gói (Tuần/Tháng/Năm) trên `RenewRentalModal` và thanh toán. | Tạo đơn gia hạn; sau khi thanh toán, `rentalExpiresAt` được cộng thêm đúng số ngày. |
| **E2E-21** | Mở trình đọc `/reader/:bookId` với sách đã số hóa | Member | 1. Mở `/reader/:bookId` của sách có ấn bản E-Book.<br>2. Chuyển trang, bật/tắt mục lục, đổi font/cỡ chữ. | Nội dung hiển thị chuẩn Unicode NFC, thanh điều khiển bottom dock không tràn/che nội dung. |
| **E2E-22** | Mở `/reader/:bookId` của sách chưa số hóa | Member | 1. Truy cập `/reader/23` (hoặc sách chưa có E-Book). | Không hiển thị nhầm nội dung *"Truyện Kiều"*, thông báo rõ sách chưa có bản đọc số. |
| **E2E-23** | Nghe đọc sách TTS (Text-to-Speech) trong Reader | Member | 1. Trong `/reader/:bookId`, chọn giọng đọc và bấm Phát.<br>2. Chuyển đoạn/tạm dừng/đổi tốc độ. | Audio phát hoặc fallback mượt mà, highlight đoạn đang đọc chính xác. |
| **E2E-24** | Hỏi đáp AI Copilot theo ngữ cảnh trang đang đọc | Member | 1. Mở panel AI Copilot trong `/reader/:bookId`.<br>2. Gửi câu hỏi về nội dung chương/trang hiện tại. | Trả lời theo ngữ cảnh sách, panel không làm vỡ bố cục trình đọc. |

---

## Nhóm 5: Lịch sử đơn hàng, Theo dõi, Hủy & Hoàn trả (E2E-25 → E2E-30)

| Mã | Tên kịch bản | Vai trò | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **E2E-25** | Phân tách đúng tab ở `/order-history` | Member | 1. Vào `/order-history`.<br>2. Kiểm tra các tab `Hoàn thành` và `Đã hủy / Thất bại`. | Đơn `Failed` / đã hủy nằm riêng ở tab `Đã hủy / Thất bại`, không gộp vào `Hoàn thành`. |
| **E2E-26** | Hủy đơn hàng & ghi Audit Log | Member | 1. Mở `/order-history/:id` của đơn còn hủy được.<br>2. Bấm `Hủy đơn` (không bị widget chat che).<br>3. Admin kiểm tra `/admin/audit-logs`. | Đơn chuyển trạng thái hủy/thất bại, hoàn tồn kho; `AuditLogs` ghi nhận `OrderCancelled`. |
| **E2E-27** | Xác nhận đã nhận hàng trên đơn đã giao | Member | 1. Mở đơn đang ở trạng thái đã giao chưa xác nhận nhận.<br>2. Bấm xác nhận đã nhận hàng. | Ghi nhận `ReceiptConfirmedAt` và giải phóng điểm F-Points chờ sang khả dụng. |
| **E2E-28** | Gửi yêu cầu hoàn trả hàng (`/refund/:orderId`) | Member | 1. Từ đơn đã nhận trong thời hạn hoàn, mở `/refund/:orderId`.<br>2. Nhập lý do, chọn `pickup`/`dropoff`, nhập STK, đính kèm ảnh và gửi. | Tạo yêu cầu hoàn trả thành công; đơn chuyển trạng thái `Chờ duyệt hoàn trả`. |
| **E2E-29** | Tra cứu vận đơn công khai `/order-tracking` | Guest / Member | 1. Mở `/order-tracking`.<br>2. Nhập mã đơn / mã vận đơn `ORD-...`. | Hiển thị tiến trình xử lý, thông tin vận chuyển và danh sách sản phẩm trong đơn. |
| **E2E-30** | Widget Live Chat không che nút thao tác trên Mobile & Desktop | Member | 1. Mở `/order-history` và `/order-history/:id` ở `1280x800` và mobile.<br>2. Kiểm tra góc dưới phải. | Bong bóng chat gọn ở góc (`52x52`), danh sách/trang chi tiết có khoảng đệm dưới, không che badge hay nút `Hủy đơn`. |

---

## Nhóm 6: Đánh giá sách & F-Points / Hạng thành viên (E2E-31 → E2E-33)

| Mã | Tên kịch bản | Vai trò | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **E2E-31** | Viết đánh giá sản phẩm đã mua & tính lại điểm trung bình | Member | 1. Vào `/my-reviews`, chọn sách đủ điều kiện.<br>2. Chấm sao, viết nhận xét và gửi. | Đánh giá được lưu, hiển thị ở `/books/:id` (nếu duyệt tự động/sau duyệt) và cập nhật rating sách. |
| **E2E-32** | Xem ví F-Points & quy tắc tích/tiêu điểm tại `/f-point` | Member | 1. Mở `/f-point`.<br>2. Kiểm tra số dư khả dụng, điểm chờ, lịch sử biến động, mở modal quy tắc. | Số liệu khớp DB; bộ lọc lịch sử và modal quy tắc hoạt động bình thường. |
| **E2E-33** | Xem hạng thành viên tại `/membership` | Member | 1. Mở `/membership`.<br>2. Kiểm tra tên hạng (`Đồng`/`Bạc`/`Vàng`...), tổng chi tiêu và quyền lợi. | Tài khoản Member luôn có hạng hợp lệ (không `null`), thanh tiến trình lên hạng hiển thị đúng. |

---

## Nhóm 7: Staff — Quản lý sách, Kho & Nhập hàng (E2E-34 → E2E-39)

| Mã | Tên kịch bản | Vai trò | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **E2E-34** | Sidebar Staff Portal hiển thị đúng phạm vi & responsive | Staff | 1. Đăng nhập `staff_khoa` ở `1440x900` và `620x668`.<br>2. Kiểm tra menu sidebar trái. | Sidebar nằm bên trái ở desktop; không hiện link Admin (`/admin/users`, `/admin/audit-logs`, `/admin/reports`, `/admin/settings`). |
| **E2E-35** | Thêm / Sửa / Ẩn sách & upload ảnh bìa tại `/staff/books` | Staff | 1. Mở `/staff/books`.<br>2. Tạo sách mới hoặc sửa giá/tồn kho sách có sẵn.<br>3. Kiểm tra lại ở Storefront `/`. | Sách mới/cập nhật phản ánh ngay trên Storefront và trang chi tiết `/books/:id`. |
| **E2E-36** | Số hóa & xuất bản E-Book + tạo segment TTS | Staff | 1. Tại `/staff/books`, mở cấu hình E-Book cho một đầu sách.<br>2. Tải lên nội dung/PDF, tạo phân đoạn TTS và xuất bản. | Member có thể mở `/reader/:bookId` đọc nội dung và nghe TTS ngay sau khi xuất bản. |
| **E2E-37** | Cảnh báo tồn kho → bấm "Lập phiếu nhập bổ sung" (`/staff/warehouse`) | Staff | 1. Mở `/staff/warehouse`, vào mục Cảnh báo tồn kho.<br>2. Bấm `Lập phiếu nhập bổ sung` trên sách sắp hết hàng. | Tự chuyển sang tab `Phiếu nhập kho` và mở modal tạo phiếu với đầu sách được điền sẵn. |
| **E2E-38** | Lập & duyệt phiếu nhập kho → cộng tồn kho + ghi Audit Log | Staff | 1. Tạo phiếu nhập kho mới (chọn NCC, sách, số lượng, đơn giá).<br>2. Bấm Duyệt phiếu.<br>3. Kiểm tra tồn kho sách, KPI phiếu chờ duyệt & `/admin/audit-logs`. | Tồn kho tăng đúng số lượng; KPI cập nhật chính xác; cột người duyệt hiển thị tên nhân viên; `AuditLogs` ghi `PurchaseOrderApproved`. |
| **E2E-39** | Quản lý Nhà cung cấp trong `/staff/warehouse` | Staff | 1. Thêm mới hoặc cập nhật thông tin Nhà cung cấp.<br>2. Chọn NCC vừa tạo khi lập phiếu nhập. | NCC lưu thành công và xuất hiện trong danh sách chọn của modal lập phiếu. |

---

## Nhóm 8: Staff & Shipper — Đơn hàng, Đóng gói, Giao vận, COD & Hoàn trả (E2E-40 → E2E-45)

| Mã | Tên kịch bản | Vai trò | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **E2E-40** | Xem chi tiết & xác nhận đơn hàng tại `/staff/orders` | Staff | 1. Mở `/staff/orders`, bấm `Chi tiết` trên 1 đơn hàng.<br>2. Xác nhận đơn. | Chỉ render **1 modal** (`role="dialog"`), không bị chồng 2 modal; trạng thái đơn chuyển sang `Đã xác nhận`. |
| **E2E-41** | Soạn sách, quét mã kiểm tra, xác nhận đóng gói & in vận đơn (`/staff/packing`) | Staff | 1. Mở `/staff/packing`, mở chi tiết đơn cần đóng gói.<br>2. Quét/nhập mã kiểm tra đủ số lượng, tick kiểm tra ngoại quan, xác nhận đóng gói.<br>3. Bấm `In phiếu đóng gói / vận đơn`. | Đơn chuyển trạng thái đã đóng gói, sinh mã vận đơn `ORD-...` và kích hoạt in phiếu giao hàng. |
| **E2E-42** | Báo sự cố kho khi đóng gói thiếu/hỏng sách (`/staff/packing`) | Staff | 1. Mở chi tiết đơn ở `/staff/packing`.<br>2. Tick `Phát hiện thiếu sách, sai sách hoặc hư hỏng`, nhập lý do và gửi. | Ghi nhận sự cố kho (`packingIssue`) và hiển thị cảnh báo rõ trên đơn. |
| **E2E-43** | Điều phối Shipper & Shipper giao thành công thu COD (`/staff/shippers` → `/shipper/orders`) | Staff → Shipper | 1. Staff phân công `shipper_duy` cho đơn đã đóng gói.<br>2. Đăng nhập `shipper_duy` tại `/shipper/orders`, nhận giao và xác nhận giao thành công + thu COD. | Đơn chuyển `Hoàn thành` (`Completed`), ghi nhận số tiền COD đã thu. |
| **E2E-44** | Đối soát COD với Shipper tại `/staff/shippers` | Staff | 1. Staff mở `/staff/shippers`, chọn `shipper_duy` có đơn COD chưa đối soát.<br>2. Thực hiện chốt đối soát COD. | Trạng thái đối soát COD chuyển `Settled`, công nợ COD của Shipper giảm tương ứng. |
| **E2E-45** | Duyệt yêu cầu hoàn trả & Shipper thu hồi hàng (`/staff/refunds` → `/shipper/orders`) | Staff → Shipper | 1. Staff mở `/staff/refunds`, kiểm tra trạng thái/phương thức tiếng Việt và bấm `Duyệt`.<br>2. Shipper `shipper_duy` xác nhận thu hồi hàng hoàn. | Staff duyệt chuyển đơn sang chờ thu hồi; sau khi Shipper xác nhận thu hồi, đơn chuyển `Hoàn trả thành công`. |

---

## Nhóm 9: Live Chat Realtime SignalR (E2E-46 → E2E-47)

| Mã | Tên kịch bản | Vai trò | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **E2E-46** | Member gửi tin nhắn Live Chat → Staff tiếp nhận & trả lời realtime | Member ↔ Staff | 1. Member `member_an` mở bong bóng chat, gửi tin nhắn.<br>2. Staff `staff_ngoc` mở `/staff/chat`, nhận phiên và phản hồi (kèm ảnh nếu có). | Hai bên nhận tin nhắn tức thì qua SignalR `/hubs/chat` không cần F5; không có lỗi console WebSocket disconnect. |
| **E2E-47** | Staff chuyển phiên chat cho Staff khác & đóng phiên chat | Staff | 1. Tại `/staff/chat`, bấm chuyển phiên cho nhân viên online khác hoặc bấm đóng phiên.<br>2. Kiểm tra ghi chú nội bộ khách hàng. | Phiên cập nhật trạng thái/người phụ trách realtime; không bị tràn ngang màn hình chat. |

---

## Nhóm 10: Admin & Bảo mật phân quyền RBAC (E2E-48 → E2E-50)

| Mã | Tên kịch bản | Vai trò | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **E2E-48** | Admin xem Báo cáo doanh thu, Top sách, Cảnh báo tồn & Cài đặt hệ thống | Admin | 1. Đăng nhập `admin_hoang`.<br>2. Kiểm tra `/admin/reports` (lọc khoảng ngày) và `/admin/settings` (sửa tỷ lệ điểm/ngưỡng miễn ship). | Báo cáo hiển thị số liệu chính xác; cấu hình hệ thống lưu và áp dụng ngay cho checkout. |
| **E2E-49** | Admin quản lý người dùng & tra cứu Audit Logs (`/admin/users`, `/admin/audit-logs`) | Admin | 1. Tạo/khóa/mở khóa tài khoản hoặc đổi role tại `/admin/users`.<br>2. Lọc nhật ký theo hành động/user tại `/admin/audit-logs`. | Tài khoản bị khóa bị chặn ngay ở request tiếp theo (`401`); Audit Logs ghi nhận đầy đủ các thao tác quan trọng. |
| **E2E-50** | Kiểm thử phân quyền chéo (RBAC & IDOR) giữa 5 vai trò | Guest / Member / Staff / Admin / Shipper | 1. `Guest` gọi `/api/cart`, `/api/chat/my-session`.<br>2. `Member A` sửa/xóa cart item của `Member B`.<br>3. `Admin` truy cập `/staff/books`, `/staff/warehouse`, `/staff/orders`, `/staff/refunds`.<br>4. `Staff` truy cập `/admin/users`, `/admin/audit-logs`. | Guest nhận `401`; IDOR cart nhận `403`; truy cập chéo role trên UI hiện trang `403` đúng nút quay về trang chủ theo vai trò; API trả `403 Forbidden`. |

---

## Nhóm 11: Trường hợp biên (Edge Cases), Ngoại lệ & Luồng tự động (E2E-51 → E2E-62)

| Mã | Tên kịch bản | Vai trò | Các bước thực hiện | Kết quả mong đợi |
| :--- | :--- | :--- | :--- | :--- |
| **E2E-51** | Chặn đăng nhập & thu hồi phiên với tài khoản bị khóa (`IsActive = false`) | Admin → Member | 1. Admin khóa tài khoản `member_giang` ở `/admin/users`.<br>2. `member_giang` đang giữ JWT gọi API hoặc thử đăng nhập lại tại `/login`. | Phiên đang mở bị chặn ngay (`401`), đăng nhập lại báo tài khoản bị khóa. |
| **E2E-52** | Tự động làm mới phiên (`Refresh Token`) khi Access Token hết hạn | Member | 1. Đăng nhập `member_an`.<br>2. Chờ hoặc giả lập Access Token hết hạn, thực hiện thao tác gọi API protected. | Interceptor tự gọi `/api/Auth/refresh-token`, cấp token mới và hoàn tất request không bắt đăng nhập lại. |
| **E2E-53** | Mua vượt tồn kho hoặc sách hết hàng (`StockCount = 0`) | Member | 1. Mở sách hết hàng hoặc tăng số lượng trong `/cart` vượt quá `StockCount`.<br>2. Thử đặt hàng tại `/checkout`. | Nút mua bị vô hiệu hóa hoặc Backend trả lỗi thiếu tồn kho, không trừ âm kho. |
| **E2E-54** | Chống Checkout giả mạo `UserId` người khác (IDOR) | Member | 1. Đăng nhập `member_an`.<br>2. Gửi `POST /api/checkout` với `userId` của `member_binh`. | API trả về `403 Forbidden`, không tạo đơn hộ người khác. |
| **E2E-55** | Hủy thanh toán MoMo / SePay & hoàn lại tồn kho khi quá hạn | Member | 1. Tạo đơn thanh toán online nhưng không thanh toán.<br>2. Kiểm tra trạng thái đơn và tồn kho sau khi hủy/quá hạn. | Đơn chuyển trạng thái thất bại/hủy, tồn kho và điểm F-Points tạm giữ (nếu có) được hoàn trả. |
| **E2E-56** | Chặn truy cập `/reader/:bookId` khi chưa mua hoặc gói thuê đã hết hạn | Member | 1. Dùng `member_giang` truy cập trực tiếp `/reader/:bookId` của sách chưa sở hữu hoặc sách đã hết hạn thuê. | Không hiển thị nội dung sách, thông báo hết quyền đọc và gợi ý mua/gia hạn. |
| **E2E-57** | Lưu & khôi phục tiến độ đọc trang (`UserReadingProgress`) | Member | 1. Mở `/reader/:bookId`, đọc đến trang bất kỳ.<br>2. Thoát ra `/my-library` và mở lại sách đó. | Hệ thống ghi nhớ đúng trang đang đọc dở và khôi phục tiến độ % trên `/my-library`. |
| **E2E-58** | Chặn hủy đơn khi đã giao cho Shipper / Đang giao | Member | 1. Mở `/order-history/:id` của đơn ở trạng thái `Shipping` / `Delivered`.<br>2. Kiểm tra nút `Hủy đơn` và gọi API hủy. | UI ẩn/khóa nút hủy; nếu gọi trực tiếp API hủy sẽ bị từ chối. |
| **E2E-59** | Chặn gửi yêu cầu hoàn trả quá hạn hoặc gửi trùng lặp | Member | 1. Truy cập `/refund/:orderId` của đơn đã quá `ReturnedDeadline` hoặc đã từng gửi yêu cầu hoàn trả. | Hệ thống từ chối tạo yêu cầu mới và hiển thị thông báo lý do rõ ràng. |
| **E2E-60** | Quản lý Danh mục thể loại & Nhà xuất bản có ràng buộc sách | Staff | 1. Tại `/staff/books`, thêm mới Danh mục và NXB.<br>2. Thử xóa Danh mục/NXB đang có sách tham chiếu. | Thêm mới thành công; xóa mục đang có sách bị chặn an toàn, tránh lỗi khóa ngoại DB. |
| **E2E-61** | Shipper báo giao hàng thất bại kèm lý do (`FailureReasons`) | Shipper | 1. Đăng nhập `shipper_duy` tại `/shipper/orders`.<br>2. Chọn đơn đang giao, bấm `Giao thất bại` và chọn lý do (vd: khách không nghe máy). | Đơn cập nhật trạng thái thất bại/lưu lý do rõ ràng, không cộng tiền COD vào công nợ Shipper. |
| **E2E-62** | Admin không thể tự khóa chính mình hoặc xóa/hạ quyền `superadmin` | Admin | 1. Đăng nhập `admin_hoang` tại `/admin/users`.<br>2. Thử khóa chính tài khoản đang đăng nhập hoặc sửa quyền `superadmin`. | Hệ thống chặn thao tác tự khóa và bảo vệ tài khoản `superadmin`. |
