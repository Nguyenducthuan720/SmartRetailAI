# Kiến trúc SmartRetailAI

Backend là một **Modular Monolith**. ASP.NET Core khởi động một tiến trình, các module dùng chung PostgreSQL và phạm vi giao dịch của yêu cầu. React gọi REST API dưới `/api/v1`. Dịch vụ FastAPI chạy độc lập để dành cho huấn luyện và suy luận ở phần AI.

| Thành phần | Trách nhiệm |
| --- | --- |
| `SmartRetailAI.API` | Controllers nhận HTTP và trả mã trạng thái. Middleware xử lý lỗi. Extensions đăng ký các phụ thuộc. Configuration chứa bước khởi tạo demo. |
| `BuildingBlocks/Domain` và `Application` | Quy tắc lỗi nghiệp vụ, phạm vi doanh nghiệp/chi nhánh và giao diện giao dịch dùng chung. |
| `BuildingBlocks/Infrastructure` | Mở giao dịch PostgreSQL, đặt ngữ cảnh người dùng cho bảo mật theo dòng và kiểm tra quyền chi nhánh. |
| `Modules/Orders` | Domain kiểm tra mã đơn và dòng hàng. Application điều phối tạo nháp, nhập CSV và đổi trạng thái. Infrastructure truy vấn và ghi PostgreSQL. |
| `Modules/Inventory` | Domain kiểm tra số lượng, lý do điều chỉnh và kho đích. Command ghi biến động. Query đọc số dư. |
| `Modules/Identity, Tenants, Warehouses, Reporting` | Đăng nhập, liệt kê doanh nghiệp, chi nhánh/kho được phép và đọc báo cáo doanh thu. |
| `Modules/Products, Forecasting, Replenishment` | Quản lý danh mục, gọi FastAPI để dự báo theo chi nhánh và xử lý đề xuất nhập kho. |
 
**Chiều phụ thuộc** là HTTP → Application → Domain. Các adapter Infrastructure triển khai giao diện của Application và được nối tại API. Solution biên dịch thư mục Domain và Application vào `SmartRetailAI.Modules`, các adapter vào `SmartRetailAI.Infrastructure`. Cách đóng gói này cho phép kiểm tra chiều phụ thuộc khi build và tránh tạo nhiều project cho các module còn trống.

**CQRS** áp dụng cho đơn hàng và kho. Ví dụ controller xác nhận đơn gọi `OrderCommands.ChangeStatus` trong giao dịch đã kiểm tra quyền. PostgreSQL khóa số dư, ghi sự kiện và giữ hàng cho toàn bộ đơn. Màn hình danh sách gọi `IOrderQueries` để đọc dữ liệu. Lệnh và truy vấn dùng chung cơ sở dữ liệu. Thao tác chuyển trạng thái và ràng buộc chống bán vượt tồn tiếp tục được bảo đảm ở PostgreSQL.

**AI** có entry point `app.main:app` và endpoint `GET /healthz`. Dịch vụ đọc dữ liệu M5 hoặc dữ liệu mô phỏng và cung cấp các endpoint dưới `/api/forecasting`. Backend hiện chạy độc lập với tình trạng sẵn sàng của AI.
