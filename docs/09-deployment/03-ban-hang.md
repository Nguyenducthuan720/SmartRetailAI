# Chạy SmartRetailAI

Mở Docker Desktop ở chế độ Linux containers. Từ thư mục chứa `docker-compose.yml`, chạy:

```powershell
docker compose up -d --build
```

Trên máy đang phát triển, Compose đọc mật khẩu dịch vụ từ `.env`. Trên máy mới, sao chép `.env.example` thành `.env` và điền ba mật khẩu ngẫu nhiên khác nhau trước lần chạy đầu. Giữ tệp này cùng với bản sao lưu dữ liệu. Tài khoản web được tạo trực tiếp trên giao diện.

- **Web:** http://localhost:8080
- **Swagger:** http://localhost:8080/swagger
- **Trạng thái:** `docker compose ps -a`. Dịch vụ `setup` kết thúc với mã 0 sau khi chuẩn bị schema và quyền. Các dịch vụ `db`, `backend`, `ai-service` và `frontend` tiếp tục chạy.
- **Dừng:** `docker compose stop`. Lần sau dùng `docker compose up -d`. Sau khi sửa mã nguồn, thêm `--build`.

## Sử dụng lần đầu

1. Chọn **Tạo tài khoản mới**, đăng ký bằng email của bạn, rồi tạo doanh nghiệp và chi nhánh.
2. Mở **Tồn kho → Tạo sản phẩm** để nhập SKU và tên. Dùng **Giao dịch kho → Nhập kho** để ghi số lượng thực có.
3. Trong **Đơn hàng**, tạo đơn, xác nhận giữ hàng và xuất kho. Đơn đã xuất đóng góp vào doanh thu và lịch sử bán tại chi nhánh.
4. Trong **Tồn kho → Dự báo và nhập hàng**, cập nhật dự báo. Mặc định mỗi SKU cần 56 ngày lịch sử theo dõi đã kết thúc. Với SKU đủ dữ liệu, bạn có thể tính đề xuất nhập, xem lý do, duyệt đặt hàng và ghi nhận khi thực sự nhận đủ hàng.

Sau khi chọn chi nhánh, **Tổng quan** hiển thị doanh thu của đơn đã xuất theo ngày Việt Nam. Chọn một ngày trên biểu đồ để xem kênh bán. Trong **Đơn chờ xuất kho**, mở đơn để kiểm tra chi tiết và ghi xuất kho. **Cảnh báo tồn kho** mặc định liệt kê SKU đang kinh doanh còn tối đa 5 đơn vị khả dụng. Bạn có thể đổi ngưỡng hiển thị, xem dự báo hoặc nhập hàng vừa nhận cho đúng SKU.

PostgreSQL của Compose lưu dữ liệu vào volume `retail-data`. Đây là database riêng của bộ dịch vụ Docker. Muốn sử dụng dữ liệu từ PostgreSQL cũ, cần lập kế hoạch sao lưu và chuyển dữ liệu riêng.

## Phân công nhân viên

Nhân viên đăng ký tài khoản web bằng email của mình. Chủ doanh nghiệp chọn đúng doanh nghiệp và chi nhánh ở đầu trang, sau đó mở **Nhân viên → Cấp quyền chi nhánh**, nhập email đã đăng ký và chọn **Bán hàng**, **Quản lý kho** hoặc cả hai. Nhân viên tải lại trang để thấy doanh nghiệp và chi nhánh vừa được giao.

Để đổi phân công, chọn **Sửa quyền** ở dòng nhân viên. **Thu hồi** yêu cầu xác nhận và chỉ áp dụng cho chi nhánh đang chọn. Khi thu hồi quyền ở chi nhánh cuối, tài khoản vẫn là thành viên doanh nghiệp và sẽ thấy thông báo chưa được phân công khi tải lại trang.

## Swagger

Gọi `POST /api/v1/auth/login`, lấy `accessToken` và điền vào **Authorize**. Lấy mã doanh nghiệp qua `GET /api/v1/tenants/me`, rồi điền `X-Tenant-Id` khi gọi API nghiệp vụ. Các API kho còn cần `branchId` từ `GET /api/v1/branches`. Đặt `source` thành `postgres` khi tạo dự báo hoặc đề xuất từ lịch sử cửa hàng.
