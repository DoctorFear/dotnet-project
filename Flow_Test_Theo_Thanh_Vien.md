# Bộ Flow Test Trình Bày Theo Từng Thành Viên (Phủ 100% 40 Use Case)

Mỗi thành viên có bộ **Flow Test xuất phát từ chính các Use Case mình phụ trách**, đồng thời **liên kết kiểm tra chéo** sang các Use Case liên quan của thành viên khác để tạo thành kịch bản end-to-end hoàn chỉnh khi trình bày với giảng viên.

---

## 1. SƠN (9 UC: `UC01, UC02, UC03, UC04, UC05, UC06, UC17, UC38, UC39`)

### Flow S1 (Mức CAO): Vòng đời Tài khoản, Phân quyền & Bảo mật Phiên (`UC01 → UC02 → UC05 → UC06 → UC03 → UC04`)
1. **Guest (`UC01`):** Vào `/register` đăng ký tài khoản mới → hệ thống tự gán hạng mặc định `Đồng` *(liên kết chéo UC40 - Huy)*.
2. **Đăng nhập thông minh (`UC02`):** Đăng nhập lần lượt 4 vai trò (`Member`, `Staff`, `Admin`, `Shipper`) → tự điều hướng đúng không gian làm việc.
3. **Hồ sơ & Đổi mật khẩu (`UC05`):** Vào `/profile` cập nhật SĐT 10 số VN, thêm tối đa 2 địa chỉ nhận hàng; đổi mật khẩu (kiểm tra regex mật khẩu mạnh) → JWT cũ bị vô hiệu hóa (`401`) và ghi log `CHANGE_PASSWORD` *(liên kết chéo UC07 - Vũ Sang)*.
4. **Admin phân quyền & khóa tài khoản (`UC06`):** Dùng `admin_hoang` vào `/admin/users` tạo nhân sự, đổi vai trò (chặn tự đổi/tự khóa & bảo vệ `superadmin`), khóa tài khoản vừa test → phiên đang mở của tài khoản đó bị chặn ngay (`401`).
5. **Khôi phục & Đăng xuất (`UC03`, `UC04`):** Kiểm tra `/forgot-password` & `/reset-password` (token sai bị chặn), sau đó bấm Đăng xuất (`UC04`) xóa sạch token và đóng kết nối SignalR.

### Flow S2 (Mức TRUNG BÌNH): Số hóa E-Book & Tư vấn Live Chat Realtime (`UC17 → UC38 → UC39`)
1. **Số hóa & Xuất bản E-Book (`UC17`):** Dùng `staff_khoa` vào `/staff/books` *(liên kết chéo UC16 - Phương)* → mở modal số hóa cho 1 đầu sách, chọn nhóm sách số, tải tệp/tạo đoạn TTS và xuất bản → kiểm tra mở đọc thử tại `/reader/:bookId` *(liên kết chéo UC18 - Thanh Sang)*.
2. **Live Chat Realtime SignalR (`UC38 ↔ UC39`):**
   - `member_an` mở bong bóng chat góc phải gửi tin nhắn & ảnh đính kèm (`UC38`).
   - `staff_khoa` mở `/staff/chat` nhận thông báo realtime qua `/hubs/chat`, tiếp nhận phiên và phản hồi dưới danh xưng `"Tư vấn viên"` (`UC39`); test chuyển phiên hoặc đóng phiên.

---

## 2. PHƯƠNG (9 UC: `UC08, UC09, UC10, UC11, UC13, UC15, UC16, UC19, UC26`)

### Flow P1 (Mức CAO): Quản trị Danh mục NXB, Đầu sách & Storefront (`UC15 → UC16 → UC10 → UC11 → UC13`)
1. **NXB & Đầu sách (`UC15`, `UC16`):** Dùng `staff_khoa` vào `/staff/books` thêm mới NXB (thử xóa NXB đang có sách → bị chặn), sau đó tạo/sửa 1 đầu sách (ảnh bìa, gallery, giá giấy, giá E-Book/thuê) *(liên kết chéo UC14 - Huy & UC17 - Sơn)*.
2. **Tìm kiếm & Chi tiết sách (`UC10`, `UC11`):** Dùng `Guest`/`Member` tại `/` tìm kiếm tiếng Việt không dấu, lọc theo NXB/thể loại/giá/sao/năm XB (`UC10`) → bấm vào `/books/:id` xem gallery zoom, thông số xuất bản, tồn kho & đánh giá (`UC11`).
3. **Yêu thích (`UC13`):** Guest bấm icon Tim trên `/` → mở modal nhắc đăng nhập; đăng nhập `member_an` bấm Tim lưu vào `/wishlist` và bỏ tim kiểm tra đồng bộ.

### Flow P2 (Mức TRUNG BÌNH): Tủ sách, Lịch sử đơn, Báo cáo PDF & Cài đặt (`UC19 → UC26 → UC08 → UC09`)
1. **Tủ sách cá nhân & Gia hạn (`UC19`):** Sau khi mua/thuê sách *(liên kết chéo UC20/UC22 - Thanh Sang)*, vào `/my-library` lọc `Sở hữu vĩnh viễn` / `Đang thuê` / `Đang đọc` và mở modal gia hạn gói thuê.
2. **Lịch sử mua & thuê (`UC26`):** Vào `/order-history` lọc theo phân loại (`Sách giấy`, `E-Book`, `Thuê`) và tab trạng thái (`Hoàn thành` tách riêng `Đã hủy / Thất bại`).
3. **Cài đặt & Báo cáo (`UC08`, `UC09`):**
   - Dùng `staff_khoa` vào `/admin/settings` xác nhận chế độ **chỉ đọc (Staff)**, sau đó dùng `admin_hoang` chỉnh 5 tham số vận hành (`UC08`) — kiểm tra tham số áp dụng ngay cho cảnh báo kho (`UC34`) & checkout (`UC23`).
   - Vào `/admin/reports` lọc khoảng ngày xem doanh thu thực thu, doanh thu thuê, top sách bán chạy và bấm **Xuất PDF** (`UC09`).

---

## 3. VŨ SANG (7 UC: `UC25, UC31, UC32, UC33, UC34, UC36, UC07`)

### Flow VS1 (Mức CAO): Vòng đời Nhập kho & Cảnh báo tồn (`UC34 → UC31 → UC32 → UC33 → UC07`)
1. **Cảnh báo tồn kho (`UC34`):** Tại `/staff/warehouse`, kiểm tra danh sách sách chạm ngưỡng tối thiểu (`LOW_STOCK_THRESHOLD`) → bấm **`Lập phiếu nhập bổ sung`**.
2. **NCC & Lập phiếu nhập (`UC31`, `UC32`):** Kiểm tra/tạo Nhà cung cấp (`UC31`), chọn NCC và nhập số lượng, đơn giá dự kiến ở tab `Phiếu nhập kho` (`UC32`).
3. **Duyệt phiếu nhập & Audit Log (`UC33`, `UC07`):** Bấm **Duyệt phiếu nhập** → tồn kho sách tăng đúng số lượng thực nhận trong 1 Transaction (`UC33`); đăng nhập `admin_hoang` mở `/admin/audit-logs` kiểm tra bản ghi `PurchaseOrderApproved` đối chiếu giá trị Trước/Sau (`UC07`).

### Flow VS2 (Mức CAO): Điều phối Shipper & Giám sát/Theo dõi đơn hàng (`UC36 → UC25`)
1. **Điều phối Shipper (`UC36`):** Dùng `staff_khoa` tại `/staff/orders` chọn đơn `Đã chuẩn bị xong` *(sau khi đóng gói ở UC35 - Huy)* và phân công cho `shipper_duy` (kiểm tra chặn nếu Shipper vượt `MaxConcurrentOrders = 5` hoặc `Inactive`).
2. **Theo dõi vận đơn phân quyền (`UC25`):**
   - `staff_khoa` tìm kiếm/lọc toàn bộ đơn vật lý trên `/staff/orders` & `/order-tracking` (`200 OK`).
   - `member_an` vào `/order-tracking` tra cứu đơn của chính mình (`200 OK`, thấy timeline & thông tin Shipper khi đang giao), thử nhập mã đơn của người khác → bị chặn **`403`**; `Guest` truy cập `/order-tracking` → chuyển về `/login`.

---

## 4. THANH SANG (8 UC: `UC20, UC21, UC22, UC24, UC28, UC29, UC30, UC18`)

### Flow TS1 (Mức CAO): Mua ngay / Giỏ hàng, Khóa kho 15p & Thanh toán (`UC20 → UC21 → UC22 → UC24`)
1. **Mua ngay & Giỏ hàng (`UC20`, `UC21`):** Dùng `member_an` test bấm `Mua ngay` tại `/books/:id` (`UC20`), và thêm nhiều loại (sách giấy + E-Book/thuê) vào `/cart`, cập nhật số lượng, chọn sản phẩm → sang `/checkout` (`UC21`).
2. **Đặt hàng & Tạm khóa kho (`UC22`):** Chọn địa chỉ, phương thức COD hoặc SePay/MoMo *(kết hợp cấn trừ F-Point UC23 - Huy)* → xác nhận đặt hàng (kiểm tra `LockBookAsync` trừ tồn kho khả dụng, chống IDOR `userId`).
3. **Thanh toán & Tự hủy quá hạn 15p (`UC24`):** Kiểm tra đơn online SePay QR (`/sepay-payment`) hoặc hủy đơn online chưa thanh toán → tồn kho và F-Point được hoàn lại; đơn hợp lệ kích hoạt sách vào `/my-library` *(UC19 - Phương)*.

### Flow TS2 (Mức CAO): Hủy đơn, Hoàn hàng & Xét duyệt hoàn trả (`UC28 → UC29 → UC30`)
1. **Hủy đơn vật lý (`UC28`):** Tạo 1 đơn COD ở trạng thái `Chờ xác nhận` → `member_an` vào `/order-history/:id` bấm **`Hủy đơn`** → tồn kho hoàn lại, ghi `OrderCancelled` *(UC07 - Vũ Sang)*; thử hủy đơn đã `Hoàn thành` → bị chặn (`400`).
2. **Hoàn hàng & Xét duyệt (`UC29`, `UC30`):**
   - Trên đơn vật lý đã giao thành công trong hạn `returnDeadline` *(sau UC37 - Huy)*, `member_an` mở `/refund/:orderId` điền lý do, phương thức `pickup`, STK và bằng chứng → gửi thành công (`Chờ duyệt hoàn trả`, `UC29`).
   - `staff_khoa` vào `/staff/refunds` xem bằng chứng và bấm **Duyệt** (`UC30`) → chuyển sang điều phối Shipper thu hồi *(UC36 - Vũ Sang, UC37 - Huy)*.

### Flow TS3 (Mức TRUNG BÌNH): Trình đọc E-Book tích hợp AI Copilot & TTS (`UC18`)
- `member_an` mở `/my-library` → bấm đọc `/reader/:bookId` trên sách đã sở hữu (`UC18`) → đọc giao diện 2 trang chuẩn Unicode NFC, bấm **Phát giọng đọc AI (TTS)** và gửi câu hỏi cho **AI Copilot**; thử dùng `member_giang` (chưa mua) mở `/reader/1` → bị chặn truy cập.

---

## 5. HUY (7 UC: `UC14, UC23, UC27, UC35, UC37, UC12, UC40`)

### Flow H1 (Mức CAO): Đóng gói tại kho → Shipper giao hàng / Giao thất bại / Thu hồi (`UC35 → UC37`)
1. **Đóng gói & Báo sự cố (`UC35`):** `staff_khoa` vào `/staff/packing` mở đơn `Đã xác nhận`, quét/nhập mã ISBN, tick kiểm tra ngoại quan và xác nhận đóng gói → chuyển `Đã chuẩn bị xong` & in phiếu giao hàng; test tick báo sự cố kho.
2. **Giao nhận của Shipper (`UC37`):** *(Sau khi Staff phân công ở UC36 - Vũ Sang)* Đăng nhập `shipper_duy` tại `/shipper/orders`:
   - Luồng thành công: Bấm `Bắt đầu giao` (`Đang giao`) → `Giao thành công` + xác nhận thu đủ COD → ghi `CodSettlementStatus = "Outstanding"` & cộng F-Point.
   - Luồng thất bại: Bấm `Giao thất bại` → bắt buộc chọn lý do từ `FailureReasons` (`Thất bại`, không ghi nợ COD).
   - Luồng thu hồi: Thu hồi đơn hoàn trả đã duyệt (`UC30`) → `Hoàn trả thành công`.

### Flow H2 (Mức TRUNG BÌNH): Danh mục, Tiêu/Xem F-Point, Đánh giá & Nâng hạng (`UC14 → UC23 → UC12 → UC27 → UC40`)
1. **Danh mục thể loại (`UC14`):** `staff_khoa` tại `/staff/books` thêm/sửa danh mục mới, thử xóa danh mục đang có sách → bị chặn (`400`).
2. **Tiêu dùng F-Point (`UC23`):** `member_an` tại `/checkout` *(UC22 - Thanh Sang)* bật dùng F-Point (`1 điểm = 100 VNĐ`, tối đa `1.000 điểm`), nhập quá số dư bị chặn, chọn gợi ý `100 điểm` → giảm `10.000 đ` vào tổng đơn.
3. **Đánh giá sách & Ví F-Point (`UC12`, `UC27`):** `member_an` vào `/my-reviews` gửi đánh giá 1–5 sao sách đã mua (`UC12`), kiểm tra biến động điểm, hạng hiện tại và modal quy tắc tại `/f-point` (`UC27`).
4. **Tự động nâng hạng (`UC40`):** Kiểm tra `TierUpgradeBackgroundService` đối soát tổng chi tiêu đơn hoàn tất để tự nâng hạng (`Đồng → Bạc → Vàng`) và áp dụng tỷ lệ tích điểm mới ở `/membership`.
