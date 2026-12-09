# API SmartRetailAI

## API đang triển khai

Swagger tại `/swagger` và tài liệu OpenAPI tại `/swagger/v1/swagger.json` liệt kê các thao tác HTTP từ các controller. Frontend dùng `/api/v1` với Bearer token. Các API nghiệp vụ nhận `X-Tenant-Id` và các thao tác tại kho dùng `branchId`.

`GET /api/v1/orders/dispatch-queue?branchId=…&page=1` trả `{total, pageSize, items}` cho đơn đang giữ hàng (`confirmed`). Mỗi trang có tối đa 10 đơn, ưu tiên đơn tạo sớm nhất rồi đến mã đơn. Tổng bao gồm toàn bộ hàng chờ của chi nhánh. Trang vượt phạm vi trả danh sách rỗng. Số trang bắt đầu từ 1.

| Nghiệp vụ | Đường dẫn hiện tại |
| --- | --- |
| Chi nhánh và kho mặc định | `/api/v1/branches` |
| Doanh thu | `/api/v1/reports/sales` |
| Dự báo | `/api/v1/forecasts` và `/api/v1/forecasts/generate` |
| Đề xuất nhập | `/api/v1/replenishments` và `/api/v1/replenishments/generate` |

Màn hình Tồn kho gửi `source: "postgres"` ở hai API generate. Nguồn này dùng lịch sử theo ngày đã kết thúc của đúng doanh nghiệp và chi nhánh, với tối thiểu 56 ngày theo dõi mỗi SKU theo cấu hình mặc định. Khi chưa có SKU đủ lịch sử, API trả thông báo để hiển thị cho người dùng. Các lựa chọn nghiên cứu `auto`, `m5` và `synthetic` vẫn dùng bộ dữ liệu thí nghiệm.

Backend mặc định dùng `postgres` khi bỏ qua `source`. Truyền `productId` khi tạo hoặc liệt kê đề xuất để thao tác với một SKU. Đề xuất đang chờ duyệt của cùng sản phẩm tại cùng chi nhánh trả về 409 khi yêu cầu tạo lặp lại từ nguồn PostgreSQL.

### Nhân viên và quyền chi nhánh

Chủ doanh nghiệp dùng Bearer token và header `X-Tenant-Id` cho hai API sau.

| Method | Đường dẫn | Kết quả |
| --- | --- | --- |
| GET | `/api/v1/tenants/members` | Danh sách theo email, vai trò chủ và quyền bán hàng, quản lý kho ở từng chi nhánh. |
| POST | `/api/v1/tenants/members` | Body gồm `email`, `branchId`, `canSell`, `canStock`. Ghi quyền cho tài khoản đã đăng ký tại một chi nhánh, trả 204. Gửi hai quyền bằng false để thu hồi quyền tại chi nhánh đó. |

Quyền ở chi nhánh khác được giữ khi sửa. Nhân viên nhận 403 khi gọi API quản lý nhân sự. Email chưa đăng ký hoặc chi nhánh ngoài doanh nghiệp trả 404. Quyền của chủ doanh nghiệp được bảo vệ (409). [Hướng dẫn chạy và thử bằng Swagger](../09-deployment/03-ban-hang.md)

### Hợp đồng xác thực v1

| Yêu cầu | Đầu vào | Kết quả |
| --- | --- | --- |
| POST `/api/v1/auth/register` | JSON `{ "email": "...", "password": "..." }` | 201 với `{ "id": "...", "email": "..." }`. Tài khoản mới chưa tham gia doanh nghiệp nào. Email hoặc mật khẩu sai định dạng trả 400, email đã đăng ký trả 409. |
| POST `/api/v1/auth/login` | JSON có `email` và `password` | 200 với `tokenType`, `accessToken`, `expiresIn` (giây) và `refreshToken`. Sai thông tin hoặc tài khoản bị khóa trả 401. |
| POST `/api/v1/auth/refresh` | JSON `{ "refreshToken": "..." }` | 200 với cặp token mới. Mỗi refresh token dùng được một lần. Token sai, hết hạn, đã dùng hoặc đã bị thu hồi trả 401. |
| POST `/api/v1/auth/logout` | Header Bearer của phiên hiện tại | 204 và thu hồi quyền làm mới của riêng phiên đó. Bearer sai hoặc hết hạn trả 401. |
| GET `/api/v1/tenants/me` | Header Bearer | 200 với mảng các cặp `id`, `name` hoặc `[]` đối với tài khoản mới. Thiếu Bearer hợp lệ trả 401. |

Access token có hiệu lực 15 phút, kể cả sau khi đăng xuất. Phiên làm mới có hạn 7 ngày tính từ lần đăng nhập. Hai yêu cầu làm mới đồng thời bằng cùng token chỉ có một yêu cầu thành công. Client cần lưu cặp token mới cùng lúc và coi token là chuỗi không phân tích nội dung.

## Danh mục đề xuất ban đầu

Bảng dưới lưu phạm vi 25 endpoint lúc thiết kế và tình trạng ở thời điểm đề xuất. Khi tích hợp, dùng đường dẫn và tham số trong Swagger của phiên bản đang chạy.

| Method | Endpoint mục tiêu | Chức năng | Nền tảng hiện có |
| --- | --- | --- | --- |
| POST | `/api/v1/auth/register` | Đăng ký tài khoản người dùng | Đã triển khai v1. |
| POST | `/api/v1/auth/login` | Đăng nhập và cấp phiên dùng token | Đã triển khai v1. |
| POST | `/api/v1/auth/refresh` | Dùng refresh token để cấp access token mới | Đã triển khai v1. |
| POST | `/api/v1/auth/logout` | Đăng xuất và thu hồi quyền làm mới của phiên | Đã triển khai v1. |
| POST | `/api/v1/tenants` | Tạo doanh nghiệp và gán người tạo làm chủ | Đã có bảng doanh nghiệp và thành viên. |
| GET | `/api/v1/tenants/me` | Liệt kê doanh nghiệp tài khoản đang tham gia | Đã triển khai v1. |
| POST | `/api/v1/tenants/members` | Chủ doanh nghiệp thêm thành viên và cấp quyền | Đã triển khai theo từng chi nhánh. |
| GET | `/api/v1/products` | Xem danh mục SKU của doanh nghiệp | Đã đọc được SKU qua màn hình tồn kho. |
| POST | `/api/v1/products` | Tạo sản phẩm, bảo đảm SKU duy nhất trong doanh nghiệp | Đã có bảng và ràng buộc duy nhất. |
| GET | `/api/v1/warehouses` | Liệt kê kho được phép truy cập | Đã có truy vấn chi nhánh. |
| POST | `/api/v1/warehouses` | Tạo chi nhánh với một kho mặc định | Đã có mô hình chi nhánh. |
| GET | `/api/v1/inventory` | Xem tồn thực tế, lượng đang giữ và lượng có thể bán tại kho | Đã có truy vấn tồn kho. |
| POST | `/api/v1/inventory/receipts` | Nhập hàng vào kho | Đã có nghiệp vụ nhập. |
| POST | `/api/v1/inventory/transfers` | Chuyển hàng giữa hai kho trong cùng doanh nghiệp | Đã có nghiệp vụ chuyển. |
| POST | `/api/v1/inventory/adjustments` | Ghi chênh lệch kiểm kê và lý do điều chỉnh | Đã có nghiệp vụ điều chỉnh. |
| GET | `/api/v1/orders` | Xem danh sách đơn của kho | Đã có truy vấn danh sách. |
| POST | `/api/v1/orders` | Tạo đơn nháp và các dòng hàng | Đã có nghiệp vụ tạo nháp. |
| GET | `/api/v1/orders/{id}` | Xem đầu đơn và chi tiết từng SKU | Đã có truy vấn chi tiết. |
| POST | `/api/v1/orders/import` | Nhập đơn từ CSV, báo trùng theo doanh nghiệp, kênh và mã gốc | Đã có nghiệp vụ nhập CSV. |
| POST | `/api/v1/orders/{id}/confirm` | Xác nhận và giữ đủ hàng cho toàn bộ đơn | Đã có chuyển trạng thái confirmed. |
| POST | `/api/v1/orders/{id}/ship` | Xuất hàng đã giữ và ghi nhận doanh thu | Đã có chuyển trạng thái shipped. |
| POST | `/api/v1/orders/{id}/cancel` | Hủy đơn nháp hoặc đơn đã xác nhận, nhả hàng nếu đã giữ | Đã có chuyển trạng thái cancelled. |
| GET | `/api/v1/reports/revenue` | Xem doanh thu đơn đã xuất theo ngày, kênh và kho | Đã có báo cáo doanh thu. |
| GET | `/api/v1/ai/forecasts` | Đọc kết quả dự báo theo SKU, kho và kỳ dự báo | Đã có bảng lưu kết quả. |
| GET | `/api/v1/ai/replenishments` | Đọc đề xuất nhập và căn cứ tính số lượng | Đã có bảng lưu đề xuất. |

## Mở rộng

Có thể bổ sung endpoint và bộ lọc tùy chọn trong v1. Khi thay đổi buộc client sửa cách gọi hoặc cách hiểu kết quả, phát hành phiên bản mới và ghi rõ lộ trình chuyển.
