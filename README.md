# SMARTRETAILAI — PROJECT SPECIFICATION

> Tài liệu đặc tả, thiết kế và định hướng triển khai khóa luận tốt nghiệp ngành Kỹ thuật phần mềm.

| Thông tin | Nội dung |
|---|---|
| Tên dự án | SmartRetailAI |
| Phiên bản tài liệu | 1.0.0 |
| Loại dự án | Khóa luận tốt nghiệp |
| Chuyên ngành | Kỹ thuật phần mềm |
| Số lượng thành viên | 01 |
| Thời gian dự kiến | 16 tuần |
| Định hướng | Backend Engineering, Software Architecture, Applied AI |
| Trạng thái | Đang phát triển |

## Chạy ứng dụng

Tại thư mục dự án, bật Docker Desktop và chạy `docker compose up -d --build`. Mở [SmartRetailAI](http://localhost:8080) để đăng ký tài khoản, tạo doanh nghiệp và chi nhánh. [Swagger](http://localhost:8080/swagger) dùng chung cổng với ứng dụng. Compose đọc cấu hình dịch vụ từ `.env` và lưu dữ liệu PostgreSQL trong volume riêng.

[Cấu hình trên máy mới và hướng dẫn sử dụng](docs/09-deployment/03-ban-hang.md)

---

# 1. GIỚI THIỆU ĐỀ TÀI

## 1.1. Tên đề tài tiếng Việt

Xây dựng nền tảng SaaS quản lý đơn hàng và tồn kho đa kho cho cửa hàng bán lẻ trực tuyến.

## 1.2. Tên đề tài tiếng Anh

Development of a SaaS Platform for Order and Multi-Warehouse Inventory Management for Online Retail Stores.

## 1.3. Tên dự án

SmartRetailAI.

## 1.4. Bối cảnh và lý do chọn đề tài

Các cửa hàng bán lẻ trực tuyến hiện nay thường tiếp nhận đơn hàng từ nhiều kênh khác nhau như Facebook, TikTok, Zalo và website.

Việc quản lý đơn hàng và tồn kho bằng các công cụ riêng lẻ hoặc bảng tính có thể dẫn đến những vấn đề:

- Dữ liệu đơn hàng không được quản lý tập trung.
- Không xác định chính xác lượng hàng có thể bán.
- Bán vượt số lượng tồn kho khi nhiều nhân viên xử lý đơn đồng thời.
- Khó theo dõi hàng hóa giữa nhiều chi nhánh.
- Thiếu khả năng truy vết lịch sử nhập, xuất và chuyển kho.
- Khó kiểm soát quyền truy cập của nhân viên.
- Quyết định nhập hàng chủ yếu dựa trên kinh nghiệm.
- Thiếu công cụ dự báo nhu cầu bán hàng.

Đề tài hướng đến xây dựng một nền tảng phần mềm tập trung, hỗ trợ nhiều doanh nghiệp sử dụng chung hệ thống nhưng đảm bảo dữ liệu được cô lập.

Hệ thống tích hợp mô hình học máy để dự báo nhu cầu bán hàng và hỗ trợ quyết định bổ sung hàng hóa.

## 1.5. Mục tiêu tổng quát

Xây dựng hệ thống quản lý đơn hàng và tồn kho đa kho theo mô hình Multi-Tenant SaaS, đảm bảo tính chính xác, nhất quán, bảo mật và khả năng mở rộng của dữ liệu, đồng thời ứng dụng Machine Learning vào dự báo nhu cầu và hỗ trợ nhập hàng.

## 1.6. Mục tiêu cụ thể

- Xây dựng hệ thống xác thực và phân quyền người dùng.
- Thiết kế mô hình Multi-Tenancy.
- Đảm bảo cô lập dữ liệu giữa các doanh nghiệp.
- Quản lý sản phẩm, SKU và chi nhánh.
- Quản lý tồn kho tại nhiều địa điểm.
- Quản lý đơn hàng từ nhiều kênh bán.
- Kiểm soát giao dịch đồng thời.
- Ngăn chặn bán vượt tồn kho.
- Quản lý lịch sử biến động hàng hóa.
- Hỗ trợ nhập đơn hàng từ CSV.
- Xây dựng báo cáo bán hàng và tồn kho.
- Xây dựng mô hình dự báo nhu cầu.
- Đề xuất số lượng và thời điểm nhập hàng.
- Kiểm thử chức năng, bảo mật và hiệu năng.
- Triển khai hệ thống bằng Docker.
- Đánh giá kết quả bằng các thí nghiệm có khả năng tái lập.

---

# 2. PHẠM VI KHÓA LUẬN

## 2.1. Đối tượng sử dụng

- Cửa hàng bán lẻ trực tuyến.
- Doanh nghiệp bán lẻ quy mô nhỏ và vừa.
- Chủ doanh nghiệp.
- Nhân viên bán hàng.
- Nhân viên quản lý kho và nhập hàng.

## 2.2. Phạm vi nghiệp vụ

- Một doanh nghiệp tương ứng với một Tenant.
- Một Tenant có nhiều chi nhánh.
- Mỗi chi nhánh có một kho mặc định.
- Một SKU có thể tồn tại tại nhiều chi nhánh.
- Số lượng tồn kho được quản lý độc lập theo chi nhánh và SKU.
- Mỗi đơn hàng thuộc một Tenant, một kênh bán và một chi nhánh xuất hàng.
- Các kênh bán sử dụng chung lượng hàng khả dụng tại chi nhánh tương ứng.
- Đơn hàng được tạo thủ công hoặc nhập từ CSV.
- Hệ thống hỗ trợ nhập, xuất, giữ hàng, chuyển kho và kiểm kê.
- Hệ thống hỗ trợ dự báo nhu cầu và đề xuất nhập hàng.
- Người có thẩm quyền phải duyệt đề xuất trước khi đặt hàng.

## 2.3. Phạm vi kỹ thuật

- Multi-Tenant Architecture.
- Clean Architecture.
- Modular Monolith.
- RESTful API.
- Authentication and Authorization.
- PostgreSQL Row-Level Security.
- Database Transaction.
- Concurrency Control.
- Idempotency.
- Stock Ledger.
- Machine Learning.
- Automated Testing.
- Containerization.
- CI/CD cơ bản.

## 2.4. Ngoài phạm vi khóa luận

Các chức năng sau không bắt buộc triển khai:

- Thanh toán gói SaaS bằng tiền thật.
- Quản lý doanh thu của nền tảng SaaS.
- Marketing và quảng cáo.
- Tích hợp trực tiếp API Shopee, TikTok Shop hoặc Facebook.
- Tích hợp đơn vị vận chuyển thực tế.
- Kế toán doanh nghiệp chuyên sâu.
- Quản lý thuế và hóa đơn điện tử.
- Quản lý nhiều kho vật lý trong cùng một chi nhánh.
- Ứng dụng Mobile Native.
- Microservices toàn phần.
- Kubernetes.
- AI Chatbot tổng quát.
- Tự động đặt hàng mà không có phê duyệt của người dùng.

Mô hình SaaS được thể hiện thông qua khả năng cung cấp hệ thống tập trung cho nhiều Tenant, quản lý người dùng và cô lập dữ liệu. Không bắt buộc triển khai mô hình thu phí thương mại.

---

# 3. CÂU HỎI NGHIÊN CỨU

## RQ-01 — Multi-Tenancy

Làm thế nào để nhiều doanh nghiệp sử dụng chung một hệ thống và cơ sở dữ liệu nhưng vẫn đảm bảo cô lập dữ liệu?

Giải pháp nghiên cứu:

- Tenant Context.
- Tenant-based Authorization.
- Composite Foreign Key.
- PostgreSQL Row-Level Security.
- Integration Testing.

## RQ-02 — Concurrency Control

Làm thế nào để đảm bảo không bán vượt tồn kho khi nhiều nhân viên đồng thời xác nhận đơn hàng?

Giải pháp nghiên cứu:

- Database Transaction.
- Row-Level Locking.
- Atomic Update.
- Database Constraint.
- Idempotency.

## RQ-03 — Demand Forecasting

Mô hình Machine Learning có cải thiện độ chính xác dự báo nhu cầu so với phương pháp dự báo đối chứng hay không?

Phương pháp đánh giá:

- Seasonal Naive.
- Moving Average.
- XGBoost hoặc mô hình phù hợp với dữ liệu.
- MAE.
- RMSE.
- WAPE.

## RQ-04 — Inventory Replenishment

Chính sách nhập hàng dựa trên dự báo có cải thiện tỷ lệ đáp ứng nhu cầu hoặc giảm tồn kho trung bình so với chính sách ngưỡng cố định hay không?

Phương pháp đánh giá:

- Mô phỏng chính sách nhập hàng.
- Fill Rate.
- Average Inventory.
- Stockout Days.
- Reproducible Experiment.

Kết quả nghiên cứu được xác định bằng thực nghiệm, không mặc định rằng mô hình đề xuất luôn tốt hơn phương pháp đối chứng.

---

# 4. ACTOR VÀ PHÂN QUYỀN

## 4.1. Platform Administrator

- Quản lý trạng thái Tenant.
- Theo dõi trạng thái hoạt động hệ thống.
- Khóa hoặc kích hoạt Tenant.
- Quản lý cấu hình nền tảng cơ bản.

Platform Administrator không mặc định có quyền đọc dữ liệu kinh doanh của Tenant.

Actor này có thể triển khai ở mức tối thiểu để phục vụ quản trị hệ thống.

## 4.2. Store Owner

- Quản lý thông tin doanh nghiệp.
- Quản lý chi nhánh.
- Quản lý thành viên.
- Phân quyền nhân viên.
- Quản lý danh mục và sản phẩm.
- Xem tồn kho toàn doanh nghiệp.
- Xem đơn hàng.
- Xem báo cáo.
- Xem kết quả dự báo.
- Duyệt đề xuất nhập hàng.

## 4.3. Sales Staff

- Tra cứu sản phẩm.
- Tra cứu tồn kho khả dụng.
- Tạo đơn hàng.
- Nhập đơn hàng từ CSV.
- Xác nhận đơn hàng.
- Hủy đơn hàng chưa xuất.
- Xem đơn hàng trong phạm vi được cấp quyền.

## 4.4. Warehouse Staff

- Nhận hàng.
- Xuất hàng.
- Chuyển kho.
- Kiểm kê.
- Điều chỉnh tồn kho.
- Xem lịch sử biến động.
- Tiếp nhận hàng hoàn nếu chức năng hoàn hàng được triển khai.

## 4.5. Purchasing Staff

- Xem kết quả dự báo.
- Xem cảnh báo thiếu hàng.
- Xem đề xuất nhập hàng.
- Duyệt hoặc từ chối đề xuất.
- Theo dõi hàng đang về.
- Xác nhận nhận hàng.

Một người dùng có thể đảm nhận nhiều vai trò.

## 4.6. AI Background Worker

- Tổng hợp dữ liệu lịch sử.
- Chuẩn bị dữ liệu đầu vào.
- Thực hiện dự báo.
- Lưu kết quả dự báo.
- Tạo đề xuất nhập hàng.
- Ghi nhận trạng thái thực thi.

Tiến trình AI phải sử dụng quyền truy cập giới hạn theo Tenant và không được tùy ý truy cập dữ liệu toàn hệ thống.

---

# 5. YÊU CẦU CHỨC NĂNG

## FR-01 — Identity and Access Management

- Đăng ký tài khoản.
- Đăng nhập.
- Đăng xuất.
- Đổi mật khẩu.
- JWT Access Token.
- Refresh Token.
- Quản lý phiên đăng nhập.
- Xác thực người dùng.
- Kiểm tra quyền truy cập API.

## FR-02 — Tenant Management

- Tạo doanh nghiệp.
- Cập nhật thông tin doanh nghiệp.
- Quản lý thành viên.
- Thêm hoặc vô hiệu hóa thành viên.
- Chuyển đổi Tenant đang làm việc.
- Kiểm tra quyền sở hữu dữ liệu.
- Quản lý trạng thái Tenant.

## FR-03 — Branch Management

- Tạo chi nhánh.
- Cập nhật chi nhánh.
- Ngừng hoạt động chi nhánh.
- Phân quyền nhân viên theo chi nhánh.
- Xem danh sách chi nhánh.
- Xem tồn kho từng chi nhánh.
- Xem tổng tồn toàn doanh nghiệp.

## FR-04 — Product Management

- Quản lý danh mục.
- Tạo sản phẩm.
- Cập nhật sản phẩm.
- Quản lý SKU.
- Quản lý giá bán.
- Quản lý trạng thái kinh doanh.
- Tìm kiếm và phân trang.
- Thiết lập thời gian giao hàng mặc định.
- Thiết lập tồn kho an toàn.

SKU là đơn vị hàng hóa nhỏ nhất được quản lý tồn kho.

Ví dụ: Áo thun đen size L và áo thun đen size XL là hai SKU độc lập.

## FR-05 — Inventory Management

- Tra cứu tồn kho thực tế.
- Tra cứu số lượng đang giữ.
- Tra cứu tồn kho khả dụng.
- Nhập kho.
- Xuất kho.
- Giữ hàng cho đơn.
- Giải phóng hàng đã giữ.
- Chuyển kho.
- Kiểm kê.
- Điều chỉnh tồn kho.
- Tra cứu lịch sử biến động.
- Cảnh báo tồn kho thấp.

## FR-06 — Order Management

- Tạo đơn hàng nháp.
- Thêm và sửa dòng sản phẩm.
- Lưu thông tin người nhận.
- Chọn kênh bán.
- Chọn chi nhánh xuất hàng.
- Xác nhận đơn.
- Giữ hàng.
- Hủy đơn.
- Xuất đơn.
- Tra cứu lịch sử đơn.
- Tìm kiếm, lọc và phân trang.

Kênh bán được hỗ trợ:

- Facebook.
- TikTok.
- Zalo.
- Website.
- Other.

## FR-07 — CSV Import

- Tải lên tệp CSV.
- Kiểm tra cấu trúc tệp.
- Kiểm tra dữ liệu từng dòng.
- Gom nhiều dòng sản phẩm thuộc cùng một đơn.
- Phát hiện đơn hàng trùng.
- Tạo đơn hàng nháp.
- Báo cáo số đơn thành công và thất bại.
- Hiển thị nguyên nhân lỗi.

Việc nhập lại cùng một đơn không được tạo thêm đơn hoặc giữ hàng lần thứ hai.

## FR-08 — Customer Information

- Lưu tên người nhận.
- Lưu số điện thoại.
- Lưu địa chỉ giao hàng.
- Lưu ghi chú đơn hàng.

Phiên bản đầu có thể lưu thông tin người nhận trực tiếp trong đơn hàng dưới dạng snapshot.

Module quản lý khách hàng độc lập là chức năng mở rộng.

## FR-09 — Purchasing and Replenishment

- Thiết lập thời gian giao hàng.
- Thiết lập tồn kho an toàn.
- Xem nhu cầu dự kiến.
- Xem hàng đang về.
- Xem đề xuất nhập.
- Duyệt hoặc từ chối đề xuất.
- Ghi nhận đơn đã đặt.
- Ghi nhận ngày dự kiến nhận.
- Xác nhận nhận hàng.
- Hủy đề xuất chưa nhận.

## FR-10 — Reporting

- Tổng số đơn hàng.
- Tổng số lượng hàng đã xuất.
- Giá trị hàng đã xuất.
- Thống kê theo ngày.
- Thống kê theo kênh bán.
- Thống kê theo chi nhánh.
- Thống kê sản phẩm bán chạy.
- Báo cáo tồn kho.
- Báo cáo hàng sắp hết.
- Báo cáo lịch sử nhập, xuất và chuyển kho.

Giá trị hàng đã xuất không đồng nghĩa với doanh thu đã thu tiền. Phiên bản đầu không triển khai kế toán hoặc đối soát thanh toán chuyên sâu.

## FR-11 — AI Demand Forecasting

- Tổng hợp dữ liệu bán hàng theo ngày.
- Chuẩn bị dữ liệu theo SKU và chi nhánh.
- Huấn luyện mô hình.
- Dự báo nhu cầu trong 7 ngày tiếp theo.
- Hỗ trợ kỳ dự báo dài hơn khi thời gian giao hàng yêu cầu.
- Lưu phiên bản mô hình.
- Lưu ngày lập dự báo.
- Hiển thị kết quả từng ngày.
- Hiển thị tổng nhu cầu dự kiến.
- So sánh kết quả dự báo với dữ liệu thực tế.
- Cảnh báo khi không đủ dữ liệu.

## FR-12 — AI Inventory Recommendation

- Tính nhu cầu dự kiến trong kỳ bảo đảm hàng.
- Xác định tồn kho khả dụng.
- Xác định tồn kho an toàn.
- Xác định hàng đang về đúng thời hạn.
- Tính số lượng cần nhập.
- Xác định thời điểm nên đặt hàng.
- Cảnh báo nguy cơ thiếu hàng trước khi hàng mới đến.
- Giải thích căn cứ đề xuất.
- Lưu lịch sử đề xuất.

## FR-13 — Audit and Monitoring

- Ghi nhận người thực hiện giao dịch.
- Ghi nhận thời điểm thực hiện.
- Ghi nhận thay đổi trạng thái đơn.
- Ghi nhận biến động tồn kho.
- Ghi nhận lỗi hệ thống.
- Theo dõi trạng thái dịch vụ.
- Theo dõi thời gian phản hồi API.

## FR-14 — Return Management (mở rộng)

- Tiếp nhận hàng hoàn.
- Kiểm tra số lượng hoàn.
- Kiểm tra tình trạng hàng.
- Nhập lại kho đối với hàng còn bán được.
- Lưu lịch sử hoàn hàng.

Chức năng này chỉ triển khai sau khi nghiệp vụ đơn hàng và tồn kho cốt lõi đã ổn định.

---

# 6. QUY TẮC NGHIỆP VỤ

## 6.1. Tenant Rules

### DN-01 — Data Isolation

Mọi dữ liệu nghiệp vụ phải thuộc đúng Tenant.

Tenant A không được đọc, sửa hoặc xóa dữ liệu của Tenant B.

### DN-02 — SKU Uniqueness

SKU phải duy nhất trong phạm vi một Tenant.

Các Tenant khác nhau được phép sử dụng cùng SKU.

### DN-03 — Tenant Context

Tenant đang hoạt động phải được xác định từ người dùng đã xác thực và quyền thành viên hợp lệ.

Không tin tưởng TenantId do Client gửi nếu chưa kiểm tra quyền.

## 6.2. Branch Rules

### CN-01 — Branch Authorization

Nhân viên chỉ được thao tác tại chi nhánh được cấp quyền.

### CN-02 — Owner Authorization

Chủ doanh nghiệp được xem dữ liệu toàn bộ chi nhánh thuộc Tenant của mình.

### CN-03 — Branch Deactivation

Không xóa vật lý chi nhánh đã phát sinh giao dịch.

Chi nhánh ngừng hoạt động không được tiếp nhận đơn mới.

## 6.3. Order Rules

### DH-01 — External Order Uniqueness

Định danh đơn nhập từ CSV gồm:

- TenantId.
- Channel.
- ExternalReference.

Không được tồn tại hai đơn nhập có cùng bộ định danh.

### DH-02 — Order Editing

Chỉ đơn ở trạng thái Draft mới được sửa dòng hàng.

### DH-03 — Order Confirmation

Đơn chỉ được xác nhận khi:

- Có ít nhất một dòng hàng.
- Số lượng từng dòng lớn hơn 0.
- Sản phẩm hợp lệ.
- Chi nhánh hợp lệ.
- Người dùng có quyền.
- Tất cả SKU đều đủ tồn kho khả dụng.

Nếu một điều kiện thất bại, toàn bộ giao dịch xác nhận phải được hoàn tác.

### DH-04 — Order State Transition

Các trạng thái cốt lõi:

- Draft.
- Confirmed.
- Shipped.
- Cancelled.

Chuyển trạng thái hợp lệ:

- Draft → Confirmed.
- Draft → Cancelled.
- Confirmed → Shipped.
- Confirmed → Cancelled.

Đơn Shipped không được hủy trực tiếp.

### DH-05 — Idempotency

Một yêu cầu xác nhận, xuất hoặc hủy đơn được gửi lại không được tạo thêm biến động tồn kho.

## 6.4. Inventory Rules

### TK-01 — Available Inventory

AvailableStock = OnHandStock - ReservedStock.

Trong mọi thời điểm:

- OnHandStock ≥ 0.
- ReservedStock ≥ 0.
- ReservedStock ≤ OnHandStock.
- AvailableStock ≥ 0.

### TK-02 — Stock Reservation

Đơn Draft không giữ hàng.

Khi xác nhận đơn:

- Tồn thực tế không thay đổi.
- Lượng giữ tăng.
- Tồn khả dụng giảm.

### TK-03 — Stock Release

Khi hủy đơn Confirmed:

- Lượng giữ giảm.
- Tồn khả dụng tăng.
- Tồn thực tế không thay đổi.

### TK-04 — Stock Shipment

Khi xuất đơn Confirmed:

- Tồn thực tế giảm.
- Lượng giữ giảm tương ứng.
- Ghi lịch sử xuất hàng.

### TK-05 — Stock Transfer

- Kho nguồn và kho đích phải khác nhau.
- Hai kho phải thuộc cùng Tenant.
- Người thực hiện phải có quyền quản lý cả hai kho.
- Chỉ được chuyển hàng khả dụng.
- Kho nguồn giảm và kho đích tăng trong cùng transaction.
- Tổng tồn doanh nghiệp không thay đổi.

Phiên bản đầu sử dụng chuyển kho tức thời, chưa quản lý trạng thái hàng đang vận chuyển giữa các kho.

### TK-06 — Stock Ledger

Mọi biến động tồn kho phải ghi nhận:

- Tenant.
- Chi nhánh.
- SKU.
- Loại giao dịch.
- Số lượng.
- Người thực hiện.
- Thời điểm.
- Chứng từ liên quan.
- Lý do nếu cần.

Lịch sử đã ghi không được sửa hoặc xóa tùy ý.

### TK-07 — Stock Adjustment

Điều chỉnh tồn kho phải có lý do.

Không được điều chỉnh khiến tồn thực tế nhỏ hơn lượng đang giữ.

### TK-08 — Concurrent Reservation

Khi nhiều giao dịch cùng giữ một SKU tại một kho, hệ thống phải đảm bảo tổng lượng giữ không vượt tồn thực tế.

## 6.5. Reporting Rules

### BC-01 — Shipped Sales Value

Giá trị hàng đã xuất bằng tổng:

Số lượng xuất × Đơn giá tại thời điểm giao dịch.

Báo cáo được nhóm theo ngày xuất, Tenant, chi nhánh và kênh bán.

### BC-02 — Cancelled Order

Đơn hủy trước khi xuất không được tính vào giá trị hàng đã xuất.

### BC-03 — Business Timezone

Múi giờ mặc định của hệ thống:

Asia/Ho_Chi_Minh.

Thời điểm lưu trữ sử dụng timestamptz.

## 6.6. AI Rules

### AI-01 — Forecast Granularity

Dự báo được thực hiện theo:

- Tenant.
- Chi nhánh.
- SKU.
- Ngày lập dự báo.
- Phiên bản mô hình.

### AI-02 — Forecast Horizon

Kỳ dự báo mặc định là 7 ngày.

Khi nghiệp vụ nhập hàng yêu cầu kỳ dài hơn, hệ thống phải có đủ dữ liệu dự báo tương ứng.

### AI-03 — Data Leakage Prevention

Chỉ sử dụng dữ liệu có thể biết tại thời điểm lập dự báo.

Không sử dụng dữ liệu bán hàng thực tế trong tương lai làm đầu vào.

### AI-04 — Missing Data

Dữ liệu chưa quan sát không được tự động coi là 0.

Ngày không có đơn xuất trong chuỗi quan sát hợp lệ được ghi nhận lượng bán bằng 0.

### AI-05 — Cold Start

Nếu SKU hoặc chi nhánh chưa đủ dữ liệu:

- Hiển thị trạng thái chưa đủ dữ liệu.
- Cho phép thiết lập ngưỡng tồn thủ công.
- Sử dụng phương pháp đối chứng đơn giản khi phù hợp.
- Không tạo kết quả dự báo giả.

### AI-06 — Model Versioning

Mỗi kết quả dự báo phải gắn với phiên bản mô hình và ngày lập dự báo.

## 6.7. Replenishment Rules

### NH-01 — Recommendation Quantity

Số lượng đề xuất nhập được xác định theo công thức:

RecommendedQuantity = max(0, ceil(ForecastDemand + SafetyStock - AvailableStock - EligibleInboundStock)).

Trong đó EligibleInboundStock là lượng hàng dự kiến về kịp thời điểm cần sử dụng.

### NH-02 — Human Approval

Đề xuất AI không tự động tạo giao dịch nhập kho.

Người có quyền phải phê duyệt trước khi đặt hàng.

### NH-03 — Incoming Inventory

Đề xuất đã đặt nhưng chưa nhận được tính vào hàng đang về.

Không tính vào tồn thực tế.

### NH-04 — Goods Receipt

Tồn thực tế chỉ tăng khi xác nhận nhận hàng thành công.

### NH-05 — Insufficient Forecast Horizon

Nếu kỳ dự báo không đủ bao phủ thời gian giao và kỳ bảo đảm hàng, hệ thống phải yêu cầu dự báo bổ sung hoặc thông báo chưa đủ dữ liệu.

### NH-06 — Recommendation Explainability

Mỗi đề xuất phải lưu:

- Nhu cầu dự kiến.
- Tồn kho an toàn.
- Tồn khả dụng.
- Hàng đang về.
- Thời gian giao.
- Kỳ bảo đảm hàng.
- Số lượng đề xuất.
- Ngày nên đặt.
- Phiên bản mô hình.
- Lý do đề xuất.

---

# 7. YÊU CẦU PHI CHỨC NĂNG

| Mã | Nhóm | Yêu cầu |
|---|---|---|
| NFR-01 | Security | Mật khẩu được băm bằng cơ chế bảo mật của ASP.NET Core Identity. |
| NFR-02 | Security | API nghiệp vụ yêu cầu xác thực và phân quyền. |
| NFR-03 | Isolation | Không truy cập chéo Tenant trong các kịch bản kiểm thử. |
| NFR-04 | Integrity | Không phát sinh tồn kho âm hoặc bán vượt tồn. |
| NFR-05 | Reliability | Giao dịch thất bại phải rollback đầy đủ. |
| NFR-06 | Idempotency | Yêu cầu lặp không tạo giao dịch trùng. |
| NFR-07 | Performance | Mục tiêu P95 dưới 500ms đối với API tra cứu phổ biến trong môi trường thử nghiệm xác định. |
| NFR-08 | Concurrency | Kiểm thử với 10, 50 và 100 yêu cầu đồng thời. |
| NFR-09 | Maintainability | Mã nguồn phân tầng, tách trách nhiệm và dễ kiểm thử. |
| NFR-10 | Observability | Có structured logging và health check. |
| NFR-11 | Deployment | Có thể dựng hệ thống bằng Docker Compose. |
| NFR-12 | Reproducibility | Thí nghiệm AI có thể chạy lại với cùng cấu hình. |
| NFR-13 | Documentation | Có tài liệu API, ERD, Use Case và hướng dẫn chạy. |
| NFR-14 | Usability | Giao diện rõ ràng, có validation và thông báo lỗi. |
| NFR-15 | Privacy | Không ghi mật khẩu, token hoặc dữ liệu nhạy cảm vào log. |

Các chỉ tiêu hiệu năng là mục tiêu cần đo lường, không phải kết quả đã đạt được.

---

# 8. KIẾN TRÚC HỆ THỐNG

## 8.1. Kiến trúc tổng thể

Hệ thống sử dụng Modular Monolith kết hợp Clean Architecture.

Backend nghiệp vụ được triển khai dưới dạng một ứng dụng ASP.NET Core.

AI Service được tách riêng bằng Python FastAPI vì có hệ sinh thái Machine Learning và vòng đời triển khai khác với Backend nghiệp vụ.

Không triển khai Microservices toàn phần trong phạm vi khóa luận.

## 8.2. Sơ đồ kiến trúc

```mermaid
flowchart TD
    U[Users] --> FE[React TypeScript]
    FE --> API[ASP.NET Core Web API]

    API --> APP[Application Layer]
    APP --> DOM[Domain Layer]
    APP --> INF[Infrastructure Layer]

    INF --> DB[(PostgreSQL)]
    INF --> CACHE[(Redis - Optional)]
    INF --> AI[Python FastAPI]

    AI --> MODEL[Machine Learning Models]

    API --> LOG[Logging and Health Checks]
    AI --> LOG
```

## 8.3. Clean Architecture

### Domain Layer

- Entities.
- Value Objects.
- Domain Rules.
- Domain Events khi cần.
- Domain Exceptions.

Không phụ thuộc Framework hoặc Database.

### Application Layer

- Use Cases.
- Commands.
- Queries.
- DTOs.
- Validators.
- Interfaces.
- Authorization Rules.
- Transaction Coordination.

### Infrastructure Layer

- PostgreSQL.
- EF Core.
- ASP.NET Core Identity.
- Repository Implementations.
- Database Functions.
- External Service Clients.
- AI Integration.
- Redis nếu cần.

### Presentation Layer

- REST API.
- Controllers hoặc Endpoints.
- Authentication.
- Middleware.
- Exception Handling.
- OpenAPI.
- HTTP Response.

## 8.4. Nguyên tắc phụ thuộc

- Domain không phụ thuộc các tầng bên ngoài.
- Application phụ thuộc Domain.
- Infrastructure triển khai abstraction của Application.
- API sử dụng Application và cấu hình Infrastructure.
- Không tạo abstraction nếu không có nhu cầu thực tế.

## 8.5. Phân chia trách nhiệm

| Thành phần | Trách nhiệm |
|---|---|
| ASP.NET Core | Điều phối nghiệp vụ, xác thực, phân quyền và API |
| PostgreSQL | Tính toàn vẹn dữ liệu, transaction, RLS và concurrency |
| Python | Huấn luyện, dự báo và đánh giá mô hình |
| React | Giao diện và tương tác người dùng |
| Docker | Đóng gói môi trường |
| Redis | Cache tùy chọn sau khi đo hiệu năng |

Không triển khai cùng một quy tắc nghiệp vụ độc lập tại nhiều tầng nếu có nguy cơ gây sai lệch kết quả.

---

# 9. CÔNG NGHỆ SỬ DỤNG

| Thành phần | Công nghệ |
|---|---|
| Backend Language | C# |
| Backend Framework | ASP.NET Core 10 LTS |
| ORM | Entity Framework Core |
| Database | PostgreSQL 16 trở lên |
| Database Driver | Npgsql |
| Authentication | ASP.NET Core Identity, JWT |
| Authorization | Policy-Based Authorization, RLS |
| Frontend | React, TypeScript |
| Build Tool | Vite |
| Styling | Tailwind CSS |
| API Client | Axios hoặc Fetch |
| Server State | TanStack Query |
| AI Language | Python |
| AI Framework | FastAPI |
| Data Processing | Pandas, NumPy |
| Machine Learning | Scikit-learn, XGBoost |
| Visualization | Recharts |
| API Documentation | OpenAPI, Swagger UI |
| Unit Testing | xUnit |
| Integration Testing | Testcontainers |
| Load Testing | k6 |
| Containerization | Docker, Docker Compose |
| CI/CD | GitHub Actions |
| Version Control | Git, GitHub |
| Monitoring | Structured Logging, Health Checks |
| Advanced Monitoring | Prometheus, Grafana nếu đủ thời gian |

Chỉ bổ sung công nghệ khi có yêu cầu nghiệp vụ hoặc mục tiêu thực nghiệm cụ thể.

---

# 10. CẤU TRÚC THƯ MỤC DỰ ÁN

```text
SmartRetailAI/
├── backend/
│   ├── SmartRetailAI.sln
│   ├── src/
│   │   ├── SmartRetailAI.API/
│   │   ├── SmartRetailAI.Domain/
│   │   ├── SmartRetailAI.Application/
│   │   └── SmartRetailAI.Infrastructure/
│   └── tests/
│       ├── SmartRetailAI.UnitTests/
│       └── SmartRetailAI.IntegrationTests/
│
├── frontend/
│   ├── src/
│   │   ├── app/
│   │   ├── assets/
│   │   ├── components/
│   │   ├── features/
│   │   ├── hooks/
│   │   ├── layouts/
│   │   ├── pages/
│   │   ├── routes/
│   │   ├── services/
│   │   ├── types/
│   │   └── utils/
│   ├── package.json
│   └── Dockerfile
│
├── ai-service/
│   ├── app/
│   │   ├── api/
│   │   ├── core/
│   │   ├── schemas/
│   │   ├── services/
│   │   └── main.py
│   ├── training/
│   ├── evaluation/
│   ├── simulation/
│   ├── models/
│   ├── tests/
│   ├── requirements.txt
│   └── Dockerfile
│
├── database/
│   └── 001-schema.sql
│
├── datasets/
│   ├── raw/
│   ├── processed/
│   └── README.md
│
├── experiments/
│   ├── configurations/
│   ├── forecasting/
│   ├── replenishment/
│   └── results/
│
├── infrastructure/
│   ├── nginx/
│   └── monitoring/
│
├── tests/
│   ├── integration/
│   ├── concurrency/
│   └── load-testing/
│
├── docs/
│   ├── 01-requirements/
│   ├── 02-use-cases/
│   ├── 03-business-rules/
│   ├── 04-database-design/
│   ├── 05-architecture/
│   ├── 06-api-specification/
│   ├── 07-ai-research/
│   ├── 08-testing/
│   ├── 09-deployment/
│   ├── 10-thesis-report/
│   └── decisions/
│
├── .github/
│   └── workflows/
├── .env.example
├── .gitignore
├── docker-compose.yml
├── PROJECT_SPECIFICATION.md
└── README.md
```

Đây là cấu trúc mục tiêu. Không bắt buộc tạo toàn bộ thư mục ngay khi khởi tạo dự án.

## 10.1. Application Layer theo Feature

```text
SmartRetailAI.Application/
├── Common/
├── Identity/
├── Tenants/
├── Branches/
├── Products/
├── Inventory/
├── Orders/
├── Reporting/
├── Forecasting/
└── Replenishment/
```

## 10.2. Ví dụ cấu trúc Feature Orders

```text
Orders/
├── Commands/
│   ├── CreateOrder/
│   ├── ConfirmOrder/
│   ├── CancelOrder/
│   └── ShipOrder/
├── Queries/
│   ├── GetOrders/
│   └── GetOrderById/
├── DTOs/
├── Validators/
└── Interfaces/
```

---

# 11. THIẾT KẾ CƠ SỞ DỮ LIỆU

## 11.1. Chiến lược Multi-Tenancy

Sử dụng mô hình Shared Database, Shared Schema.

Các bảng nghiệp vụ sử dụng tenant_id để xác định quyền sở hữu dữ liệu.

Áp dụng:

- Composite Primary Key khi phù hợp.
- Composite Foreign Key chứa tenant_id.
- Unique Constraint theo Tenant.
- PostgreSQL Row-Level Security.
- Transaction-scoped Tenant Context.
- Database Role có quyền tối thiểu.

## 11.2. Danh sách bảng nghiệp vụ cốt lõi

| STT | Bảng | Chức năng |
|---|---|---|
| 1 | tenant | Doanh nghiệp |
| 2 | member | Thành viên doanh nghiệp |
| 3 | branch | Chi nhánh và kho mặc định |
| 4 | branch_access | Quyền theo chi nhánh |
| 5 | category | Danh mục sản phẩm |
| 6 | product | Sản phẩm và SKU |
| 7 | promotion | Lịch khuyến mãi |
| 8 | sales_order | Đơn hàng |
| 9 | sales_line | Chi tiết đơn |
| 10 | stock_balance | Số dư tồn kho |
| 11 | stock_event | Lịch sử biến động |
| 12 | stock_observation | Lịch sử tồn khả dụng |
| 13 | forecast | Thông tin lần dự báo |
| 14 | forecast_day | Kết quả dự báo từng ngày |
| 15 | replenishment | Đề xuất và theo dõi nhập hàng |

Giữ nguyên 15 bảng nghiệp vụ hiện có làm nền tảng.

Các bảng xác thực của ASP.NET Core Identity được quản lý riêng.

## 11.3. Bảng mở rộng

Chỉ bổ sung khi nghiệp vụ yêu cầu:

- customer.
- supplier.
- audit_log.
- order_status_history.
- sales_return.
- sales_return_line.
- import_batch.
- idempotency_key.

Không bắt buộc tăng số lượng bảng để tạo độ phức tạp hình thức.

## 11.4. Ràng buộc dữ liệu

- SKU duy nhất trong Tenant.
- Đơn CSV duy nhất theo Tenant, Channel và ExternalReference.
- Số lượng đơn hàng lớn hơn 0.
- Giá bán không âm.
- Tồn thực tế không âm.
- Lượng giữ không âm.
- Lượng giữ không vượt tồn thực tế.
- Kho nguồn khác kho đích.
- Các khóa ngoại không tham chiếu chéo Tenant.
- Dự báo từng ngày không âm.
- Không tạo nhiều lần nhận cho cùng một đề xuất trong mô hình nhận đủ một lần.

## 11.5. Quản lý Schema

Schema PostgreSQL hiện tại được sử dụng làm nguồn thiết kế ban đầu.

Mọi thay đổi schema phải được lưu thành migration có phiên bản.

Nếu sử dụng SQL-first:

- SQL Migration là nguồn quản lý schema nghiệp vụ.
- EF Core Mapping phải đồng bộ với SQL.
- Không sử dụng EnsureCreated để tự tạo lại schema nghiệp vụ.
- Không để EF Core Migration và SQL Migration thay đổi cùng một bảng một cách độc lập.

ASP.NET Core Identity có thể sử dụng migration riêng cho schema xác thực.

## 11.6. Index Strategy

Xem xét index cho:

- tenant_id.
- tenant_id, sku.
- tenant_id, branch_id.
- tenant_id, branch_id, product_id.
- tenant_id, channel, external_ref.
- tenant_id, branch_id, status.
- tenant_id, shipped_at.
- tenant_id, branch_id, product_id, occurred_at.

Index được lựa chọn dựa trên truy vấn thực tế và EXPLAIN ANALYZE.

---

# 12. BẢO MẬT VÀ CÔ LẬP DỮ LIỆU

## 12.1. Authentication

- Sử dụng ASP.NET Core Identity.
- Mật khẩu được băm bằng cơ chế chuẩn của Framework.
- JWT có thời hạn.
- Refresh Token có cơ chế thu hồi.
- Không lưu mật khẩu dạng văn bản thuần.
- Không ghi token vào log.

## 12.2. Authorization

Kiểm tra đồng thời:

- Người dùng đã xác thực.
- Tenant đang hoạt động.
- Người dùng thuộc Tenant.
- Người dùng có quyền nghiệp vụ.
- Người dùng có quyền tại chi nhánh.

## 12.3. PostgreSQL RLS

Mỗi transaction nghiệp vụ thiết lập Tenant Context:

```sql
BEGIN;

SELECT
    set_config('retail.tenant_id', $1, true),
    set_config('retail.subject', $2, true);

-- Business queries

COMMIT;
```

TenantId và Subject phải được truyền bằng tham số truy vấn.

Không sử dụng giá trị TenantId chưa được xác thực từ Client.

## 12.4. Database Role

Tài khoản ứng dụng:

- Không có SUPERUSER.
- Không có BYPASSRLS.
- Không sở hữu bảng nghiệp vụ.
- Không có quyền thay đổi schema.
- Không được sửa trực tiếp lịch sử tồn kho.
- Không được tự ý thay đổi phân quyền.

Tài khoản migration và tài khoản ứng dụng phải được tách riêng.

Các database function có quyền nâng cao phải được kiểm tra quyền thực thi và phạm vi dữ liệu.

## 12.5. Security Testing

Kiểm thử:

- Truy cập chéo Tenant.
- Truy cập chi nhánh không được cấp quyền.
- Sửa ID đối tượng trong URL.
- JWT hết hạn.
- Token không hợp lệ.
- SQL Injection.
- CSV không hợp lệ.
- Truy cập API không có quyền.
- Rò rỉ Tenant Context khi tái sử dụng database connection.
- Truy cập trái phép kết quả dự báo.

---

# 13. TRANSACTION VÀ CONCURRENCY CONTROL

## 13.1. Xác nhận đơn hàng

```mermaid
flowchart TD
    A[Confirm Order] --> B[Validate Permission]
    B --> C[Begin Transaction]
    C --> D[Lock Order]
    D --> E[Lock Stock Balances]
    E --> F{Enough Stock?}
    F -- No --> G[Rollback]
    F -- Yes --> H[Reserve All Items]
    H --> I[Update Order Status]
    I --> J[Commit]
```

## 13.2. Nguyên tắc xử lý

- Khóa đơn hàng trước khi thay đổi trạng thái.
- Khóa số dư theo thứ tự xác định.
- Kiểm tra tồn kho trong transaction.
- Giữ đủ tất cả dòng hàng.
- Ghi lịch sử biến động.
- Cập nhật trạng thái đơn.
- Commit toàn bộ hoặc rollback toàn bộ.

## 13.3. Deadlock Prevention

Thống nhất thứ tự khóa theo:

- TenantId.
- BranchId.
- ProductId.

Khi PostgreSQL phát hiện Deadlock, hệ thống phải rollback và xử lý lỗi phù hợp.

Chỉ retry transaction khi thao tác có thể thực hiện lại an toàn.

## 13.4. Kịch bản thực nghiệm

Kịch bản 1:

- Tồn kho ban đầu: 1.
- Hai nhân viên đồng thời xác nhận hai đơn.
- Mỗi đơn mua 1 sản phẩm.
- Kỳ vọng: một đơn thành công.

Kịch bản 2:

- Tồn kho ban đầu: 10.
- 100 yêu cầu xác nhận đồng thời.
- Mỗi yêu cầu mua 1 sản phẩm.
- Kỳ vọng: tối đa 10 đơn được xác nhận.

Kịch bản 3:

- Đơn có nhiều SKU.
- Một SKU không đủ tồn.
- Kỳ vọng: toàn bộ giao dịch rollback.

Kịch bản 4:

- Gửi lại yêu cầu xuất hàng.
- Kỳ vọng: không phát sinh lần xuất thứ hai.

Kịch bản 5:

- Hai giao dịch chuyển kho ngược chiều.
- Kỳ vọng: không sai lệch tổng tồn và xử lý được xung đột.

---

# 14. THIẾT KẾ RESTFUL API

Base URL: /api/v1

## 14.1. Authentication

| Method | Endpoint |
|---|---|
| POST | /auth/register |
| POST | /auth/login |
| POST | /auth/refresh |
| POST | /auth/logout |

## 14.2. Tenants and Branches

| Method | Endpoint |
|---|---|
| POST | /tenants |
| GET | /tenants/me |
| GET | /tenants/{id} |
| POST | /tenants/{id}/members |
| GET | /branches |
| POST | /branches |
| PUT | /branches/{id} |
| PUT | /branches/{id}/members/{subject} |

## 14.3. Products

| Method | Endpoint |
|---|---|
| GET | /categories |
| POST | /categories |
| GET | /products |
| POST | /products |
| GET | /products/{id} |
| PUT | /products/{id} |
| PATCH | /products/{id}/status |

## 14.4. Inventory

| Method | Endpoint |
|---|---|
| GET | /inventory |
| GET | /inventory/events |
| POST | /inventory/receipts |
| POST | /inventory/transfers |
| POST | /inventory/adjustments |

## 14.5. Orders

| Method | Endpoint |
|---|---|
| GET | /orders |
| POST | /orders |
| GET | /orders/{id} |
| PUT | /orders/{id} |
| POST | /orders/{id}/confirm |
| POST | /orders/{id}/cancel |
| POST | /orders/{id}/ship |
| POST | /orders/import |

## 14.6. Reporting

| Method | Endpoint |
|---|---|
| GET | /reports/dashboard |
| GET | /reports/sales |
| GET | /reports/inventory |
| GET | /reports/top-products |

## 14.7. Forecasting

| Method | Endpoint |
|---|---|
| GET | /forecasts |
| GET | /forecasts/{id} |
| POST | /forecasts/generate |
| GET | /forecasts/jobs/{id} |

## 14.8. Replenishment

| Method | Endpoint |
|---|---|
| GET | /replenishments |
| POST | /replenishments/generate |
| POST | /replenishments/{id}/approve |
| POST | /replenishments/{id}/receive |
| POST | /replenishments/{id}/cancel |

## 14.9. API Standards

- Sử dụng HTTP Status Code đúng ngữ nghĩa.
- Sử dụng Problem Details cho lỗi.
- Hỗ trợ phân trang.
- Hỗ trợ tìm kiếm và lọc.
- Validation tại API.
- Không trả thông tin lỗi nội bộ cho Client.
- Có OpenAPI Documentation.
- Có Request Correlation ID khi cần.

HTTP Status Code chính:

- 200: Thành công.
- 201: Tạo thành công.
- 202: Đã tiếp nhận tác vụ bất đồng bộ.
- 204: Thành công không có nội dung.
- 400: Dữ liệu không hợp lệ.
- 401: Chưa xác thực.
- 403: Không có quyền.
- 404: Không tìm thấy.
- 409: Xung đột dữ liệu hoặc trạng thái.
- 500: Lỗi hệ thống.

Danh sách API là thiết kế dự kiến và được cập nhật theo Use Case thực tế.

---

# 15. THIẾT KẾ FRONTEND

## 15.1. Các màn hình chính

### Authentication

- Login.
- Register.
- Select Tenant.

### Dashboard

- Tổng số đơn.
- Giá trị hàng đã xuất.
- Tồn kho.
- Sản phẩm sắp hết.
- Biểu đồ bán hàng.
- Đề xuất nhập hàng.

### Tenant Management

- Thông tin doanh nghiệp.
- Thành viên.
- Phân quyền.

### Branch Management

- Danh sách chi nhánh.
- Chi tiết chi nhánh.
- Tồn kho từng chi nhánh.

### Product Management

- Danh sách sản phẩm.
- Tạo sản phẩm.
- Cập nhật sản phẩm.
- Danh mục.

### Inventory Management

- Tồn kho hiện tại.
- Nhập kho.
- Chuyển kho.
- Kiểm kê.
- Lịch sử biến động.

### Order Management

- Danh sách đơn.
- Tạo đơn.
- Chi tiết đơn.
- Nhập CSV.
- Xác nhận đơn.
- Hủy đơn.
- Xuất đơn.

### Reporting

- Báo cáo bán hàng.
- Báo cáo tồn kho.
- Báo cáo theo kênh.
- Báo cáo theo chi nhánh.

### AI Forecasting

- Chọn SKU.
- Chọn chi nhánh.
- Chọn kỳ dự báo.
- Biểu đồ dự báo.
- Lịch sử dự báo.
- Trạng thái dữ liệu.

### Replenishment

- Danh sách đề xuất.
- Chi tiết căn cứ đề xuất.
- Phê duyệt.
- Theo dõi hàng đang về.
- Xác nhận nhận hàng.

## 15.2. Nguyên tắc Frontend

- Tổ chức theo Feature.
- Tách API Client khỏi UI Component.
- Tái sử dụng Component hợp lý.
- Không thực hiện nghiệp vụ tồn kho quan trọng tại Client.
- Frontend không thay thế Backend Authorization.
- Hiển thị Loading, Error và Empty State.
- Có Validation.
- Không sử dụng dữ liệu giả trong phiên bản nghiệm thu cuối nếu không ghi rõ.

---

# 16. THIẾT KẾ AI SERVICE

## 16.1. Mục tiêu

Ứng dụng Machine Learning để dự báo lượng bán theo SKU và chi nhánh, từ đó hỗ trợ xác định nhu cầu bổ sung hàng.

Không sử dụng AI chỉ để tạo nội dung hoặc Chatbot nhằm tăng số lượng chức năng.

## 16.2. Dataset

Sử dụng bộ dữ liệu M5 Forecasting của Walmart.

Nguồn tham khảo:

https://github.com/Mcompetitions/M5-methods

Cần kiểm tra nguồn tải dữ liệu, điều khoản sử dụng và ghi nhận nguồn trong báo cáo khóa luận.

Ánh xạ:

- Store ID → Branch.
- Item ID → SKU.
- Daily Sales → Daily Sold Quantity.

Dữ liệu M5 phục vụ nghiên cứu AI.

Dữ liệu hai Tenant dùng kiểm thử bảo mật được tạo riêng.

## 16.3. Phạm vi thực nghiệm

- Khoảng 50 SKU.
- Hai cửa hàng.
- Có nhóm hàng bán đều.
- Có nhóm hàng bán chậm.
- Chọn mẫu dựa trên tập huấn luyện.
- Lưu danh sách SKU đã chọn.
- Lưu cấu hình thí nghiệm.

## 16.4. Dữ liệu đầu vào

- Date.
- BranchId.
- ProductId.
- TotalSoldQuantity.
- AverageSellingPrice.
- PromotionIndicator.
- DayOfWeek.
- Month.
- StockoutHours nếu có dữ liệu hợp lệ.

Các trường không tồn tại trong dataset phải được ghi nhận là thiếu hoặc loại khỏi mô hình tương ứng.

Không tự tạo nhãn khuyến mãi hoặc lịch sử hết hàng rồi trình bày như dữ liệu thực tế.

## 16.5. Feature Engineering

- Lag 1.
- Lag 7.
- Lag 14.
- Lag 28.
- Rolling Mean 7.
- Rolling Mean 14.
- Rolling Mean 28.
- Day of Week.
- Weekend Indicator.
- Month.
- Known Future Calendar Features.

Rolling Feature phải được dịch thời gian phù hợp để không sử dụng giá trị mục tiêu tương lai.

## 16.6. Baseline Models

### Seasonal Naive

Sử dụng lượng bán của cùng thứ tuần trước làm dự báo.

### Moving Average

Sử dụng trung bình lượng bán của một cửa sổ lịch sử đã xác định.

## 16.7. Machine Learning Model

Ưu tiên XGBoost Regressor.

Có thể thử nghiệm Random Forest nếu đủ thời gian.

Không bắt buộc triển khai Deep Learning nếu không có cơ sở cho thấy cần thiết.

## 16.8. Training Strategy

- Chia dữ liệu theo thứ tự thời gian.
- Tập huấn luyện dùng để xây dựng mô hình.
- Tập validation dùng để chọn tham số.
- Tập test dùng để đánh giá cuối cùng.
- Không Random Split chuỗi thời gian.
- Sử dụng Rolling-Origin Evaluation.
- Dự báo 7 ngày tại mỗi mốc.
- Các mô hình sử dụng cùng kỳ đánh giá.
- Không tối ưu tham số dựa trên tập test.

## 16.9. Evaluation Metrics

### MAE

Trung bình sai số tuyệt đối giữa giá trị thực tế và dự báo.

Đơn vị: sản phẩm.

### RMSE

Căn bậc hai của trung bình bình phương sai số.

Nhạy hơn với các sai số lớn.

### WAPE

Tổng sai số tuyệt đối chia tổng giá trị thực tế, nhân 100%.

Nếu tổng lượng bán thực tế bằng 0, WAPE không xác định và phải được báo cáo phù hợp.

## 16.10. Model Evaluation

Bảng kết quả dự kiến:

| Model | MAE | RMSE | WAPE | MAE nhóm bán chậm |
|---|---|---|---|---|
| Seasonal Naive | TBD | TBD | TBD | TBD |
| Moving Average | TBD | TBD | TBD | TBD |
| XGBoost | TBD | TBD | TBD | TBD |

TBD được thay bằng kết quả thực nghiệm sau khi chạy mô hình.

Không tự điền kết quả giả định vào báo cáo.

## 16.11. Model Versioning

Mỗi mô hình lưu:

- Model Version.
- Training Date.
- Dataset Version.
- Feature Configuration.
- Training Period.
- Validation Period.
- Test Period.
- Hyperparameters.
- Evaluation Metrics.

## 16.12. AI Service API

| Method | Endpoint | Chức năng |
|---|---|---|
| GET | /health | Kiểm tra trạng thái |
| GET | /model/info | Thông tin mô hình |
| POST | /predict | Dự báo nhu cầu |
| POST | /recommend | Tính đề xuất nhập |

AI Service không được công khai trực tiếp cho người dùng cuối nếu không có yêu cầu.

Backend kiểm tra quyền, chuẩn bị dữ liệu đầu vào, gọi AI Service và lưu kết quả đúng Tenant.

---

# 17. NGHIÊN CỨU CHÍNH SÁCH NHẬP HÀNG

## 17.1. Chính sách đối chứng

Fixed Reorder Point.

Đặt hàng khi vị thế tồn kho giảm đến ngưỡng cố định.

Ngưỡng được thiết lập từ dữ liệu huấn luyện hoặc validation.

## 17.2. Chính sách đề xuất

Forecast-Based Replenishment.

Sử dụng:

- Nhu cầu dự báo.
- Tồn kho khả dụng.
- Tồn kho an toàn.
- Hàng đang về.
- Thời gian giao.
- Kỳ bảo đảm hàng.

## 17.3. Ví dụ

- Nhu cầu dự kiến: 20.
- Tồn kho an toàn: 3.
- Tồn khả dụng: 8.
- Hàng về kịp kỳ: 5.

Số lượng đề xuất:

20 + 3 - 8 - 5 = 10 sản phẩm.

## 17.4. Mô phỏng

Hai chính sách phải sử dụng cùng:

- Chuỗi nhu cầu.
- Tồn kho đầu kỳ.
- Thời gian giao.
- Lịch xem xét đặt hàng.
- Quy tắc tiếp nhận hàng.
- Điều kiện thiếu hàng.
- Phạm vi thời gian đánh giá.

Các tham số phải được công bố và lưu lại.

## 17.5. Chỉ số đánh giá

- Fill Rate.
- Average Daily Inventory.
- Stockout Days.
- Total Replenishment Quantity.
- Number of Replenishment Orders.

Fill Rate được tính bằng tổng số đơn vị đáp ứng chia tổng số đơn vị được yêu cầu.

Average Daily Inventory được tính bằng trung bình tồn cuối ngày trong kỳ mô phỏng.

## 17.6. Bảng kết quả

| Policy | Fill Rate | Average Inventory | Stockout Days |
|---|---|---|---|
| Fixed Reorder Point | TBD | TBD | TBD |
| Forecast-Based | TBD | TBD | TBD |

So sánh tại mức tồn kho tương đương hoặc mức đáp ứng tương đương.

Không kết luận một chính sách tốt hơn chỉ dựa trên một chỉ số.

## 17.7. Giới hạn nghiên cứu

M5 ghi nhận lượng bán quan sát được, không phải toàn bộ nhu cầu thực tế.

Lượng bán có thể thấp hơn nhu cầu khi hết hàng.

Tồn đầu kỳ, thời gian giao và ngưỡng nhập được mô phỏng nếu không có dữ liệu thực tế.

Kết luận chỉ áp dụng trong phạm vi mẫu và giả định đã công bố.

---

# 18. KIỂM THỬ HỆ THỐNG

## 18.1. Unit Testing

Kiểm thử:

- Tính tồn khả dụng.
- Kiểm tra trạng thái đơn.
- Validation số lượng.
- Tính giá trị đơn.
- Tính đề xuất nhập.
- Kiểm tra kỳ dự báo.
- Quy tắc chuyển trạng thái.

## 18.2. Integration Testing

Sử dụng PostgreSQL thực hoặc Testcontainers.

Kiểm thử:

- Database Constraint.
- RLS.
- Composite Foreign Key.
- Transaction.
- Stock Ledger.
- CSV Import.
- Order Confirmation.
- Stock Transfer.
- Replenishment Receipt.

Không chỉ sử dụng In-Memory Database để kết luận PostgreSQL RLS hoặc Concurrency hoạt động đúng.

## 18.3. Acceptance Testing

| Mã | Kịch bản | Kết quả mong đợi |
|---|---|---|
| AT-01 | Hai Tenant dùng cùng SKU | Dữ liệu độc lập |
| AT-02 | Đọc đơn của Tenant khác | Bị từ chối |
| AT-03 | Nhân viên thao tác kho ngoài quyền | Bị từ chối |
| AT-04 | Nhập lại CSV | Không tạo đơn trùng |
| AT-05 | Xác nhận đơn đủ tồn | Giữ hàng thành công |
| AT-06 | Xác nhận đơn thiếu một SKU | Rollback toàn bộ |
| AT-07 | Hai đơn mua sản phẩm cuối | Chỉ một đơn thành công |
| AT-08 | Hủy đơn Confirmed | Giải phóng lượng giữ |
| AT-09 | Xuất đơn | Giảm tồn đúng số lượng |
| AT-10 | Gửi lại yêu cầu xuất | Không trừ kho lần nữa |
| AT-11 | Chuyển kho | Tổng tồn không đổi |
| AT-12 | Điều chỉnh tồn không hợp lệ | Bị từ chối |
| AT-13 | Báo cáo đơn đã xuất | Giá trị chính xác |
| AT-14 | Dự báo 7 ngày | Có đủ 7 giá trị |
| AT-15 | Ngày khuyến mãi không có đơn | Có dòng dữ liệu lượng bán 0 |
| AT-16 | Thiếu lịch sử quan sát kho | StockoutHours là NULL |
| AT-17 | Kỳ dự báo ngắn hơn thời gian giao | Từ chối hoặc yêu cầu bổ sung |
| AT-18 | Duyệt đề xuất nhập | Tồn thực tế không tăng |
| AT-19 | Xác nhận nhận hàng | Tồn thực tế tăng đúng một lần |
| AT-20 | Tenant khác đọc kết quả AI | Bị từ chối |

## 18.4. Load Testing

Công cụ: k6.

Các API thử nghiệm:

- GET Products.
- GET Inventory.
- GET Orders.
- POST Create Order.
- POST Confirm Order.

Mức tải:

- 10 người dùng ảo.
- 50 người dùng ảo.
- 100 người dùng ảo.

Chỉ số:

- Average Response Time.
- P95 Response Time.
- Throughput.
- Error Rate.
- Database CPU và tài nguyên nếu đo được.

Lỗi nghiệp vụ dự kiến do hết hàng phải được phân biệt với lỗi hệ thống.

## 18.5. Performance Optimization

- Phân tích truy vấn chậm.
- EXPLAIN ANALYZE.
- Kiểm tra Index.
- Kiểm tra N+1 Query.
- Pagination.
- Projection.
- Connection Pooling.
- Redis Cache nếu kết quả đo cho thấy cần thiết.

Không sử dụng Cache làm nguồn quyết định cuối cùng cho số lượng tồn kho khả dụng khi xác nhận đơn.

---

# 19. DEPLOYMENT VÀ DEVOPS

## 19.1. Docker Compose

Các dịch vụ bắt buộc:

- frontend.
- backend.
- postgres.
- ai-service.

Dịch vụ tùy chọn:

- redis.
- nginx.
- prometheus.
- grafana.

## 19.2. Environment Configuration

- Database Connection String.
- JWT Configuration.
- AI Service URL.
- Application Environment.
- Logging Configuration.

Không commit:

- Mật khẩu.
- API Key.
- JWT Secret.
- Production Connection String.
- Dữ liệu khách hàng thực.
- Dataset lớn nếu không cần thiết.

Cung cấp .env.example để hướng dẫn cấu hình.

## 19.3. CI Pipeline

Khi tạo Pull Request hoặc Push:

- Restore dependencies.
- Build Backend.
- Run Unit Tests.
- Run Integration Tests khi môi trường hỗ trợ.
- Build Frontend.
- Run AI Tests.
- Kiểm tra lỗi build.

## 19.4. Monitoring

Mức tối thiểu:

- Health Check.
- Structured Logging.
- Error Logging.
- Request Duration.
- Database Connectivity.
- AI Service Connectivity.

Prometheus và Grafana được bổ sung nếu còn thời gian.

## 19.5. Deployment Environment

- Development.
- Testing.
- Demo.

Không bắt buộc mua VPS hoặc triển khai hệ thống thương mại thật.

Có thể bảo vệ khóa luận bằng môi trường Docker Compose chạy ổn định trên máy cá nhân hoặc máy chủ demo.

---

# 20. QUY TRÌNH QUẢN LÝ MÃ NGUỒN

## 20.1. Git Branch Strategy

- main: phiên bản ổn định.
- develop: tích hợp chức năng.
- feature/*: phát triển chức năng.
- fix/*: sửa lỗi.
- docs/*: cập nhật tài liệu.

## 20.2. Commit Convention

- feat: chức năng mới.
- fix: sửa lỗi.
- refactor: cải thiện cấu trúc.
- test: bổ sung kiểm thử.
- docs: cập nhật tài liệu.
- chore: cấu hình hoặc bảo trì.
- perf: tối ưu hiệu năng.

Ví dụ:

```text
feat: implement tenant authorization
feat: add stock reservation workflow
fix: prevent duplicate CSV orders
test: verify concurrent stock reservation
docs: update database specification
```

## 20.3. Development Principles

- Không sao chép nguyên dự án GitHub thành khóa luận.
- Tham khảo kiến trúc và kỹ thuật có nguồn rõ ràng.
- Kiểm tra giấy phép trước khi tái sử dụng mã nguồn.
- Ghi nhận nguồn tham khảo.
- Không thêm công nghệ khi chưa có mục đích.
- Không commit code chưa build được vào main.
- Mỗi chức năng quan trọng phải có kiểm thử.
- Mọi thay đổi nghiệp vụ phải cập nhật tài liệu liên quan.

## 20.4. Architecture Decision Record

Các quyết định kiến trúc quan trọng được lưu trong docs/decisions/.

Danh sách dự kiến:

- ADR-001: Modular Monolith.
- ADR-002: Shared Database Multi-Tenancy.
- ADR-003: PostgreSQL Row-Level Security.
- ADR-004: Stock Ledger.
- ADR-005: Concurrency Control Strategy.
- ADR-006: Independent AI Service.
- ADR-007: SQL-first Schema Management.

Mỗi ADR gồm:

- Bối cảnh.
- Vấn đề.
- Các phương án.
- Quyết định.
- Lý do.
- Hệ quả và giới hạn.

---

# 21. LỘ TRÌNH TRIỂN KHAI

## PHASE 01 — Requirement Analysis

Thời gian: Tuần 1.

- [ ] Chốt tên đề tài.
- [ ] Xác định vấn đề nghiên cứu.
- [ ] Chốt phạm vi.
- [ ] Xác định Actor.
- [ ] Hoàn thiện Functional Requirements.
- [ ] Hoàn thiện Non-functional Requirements.
- [ ] Hoàn thiện Business Rules.
- [ ] Xây dựng Use Case Diagram.
- [ ] Đặc tả Use Case quan trọng.
- [ ] Xác định tiêu chí nghiệm thu.
- [ ] Khảo sát hệ thống liên quan.

Đầu ra:

- SRS.
- Use Case Specification.
- Business Rules.
- Research Questions.

Điều kiện hoàn thành:

Yêu cầu rõ ràng, có thể triển khai và kiểm thử.

## PHASE 02 — Database and Architecture Design

Thời gian: Tuần 2.

- [ ] Hoàn thiện ERD.
- [ ] Hoàn thiện Data Dictionary.
- [ ] Review 001-schema.sql.
- [ ] Rà soát quyền PostgreSQL trong RetailDatabaseSetup.cs.
- [ ] Kiểm tra Primary Key và Foreign Key.
- [ ] Kiểm tra Unique Constraint.
- [ ] Kiểm tra RLS.
- [ ] Kiểm tra Stock Ledger.
- [ ] Kiểm tra Transaction.
- [ ] Chạy Database Integration Tests.
- [ ] Chạy Concurrent Reservation Test.
- [ ] Thiết kế kiến trúc hệ thống.
- [ ] Xác định API Specification.

Đầu ra:

- ERD.
- SQL Schema.
- Data Dictionary.
- Architecture Diagram.
- Database Test Report.

Điều kiện hoàn thành:

Schema chạy được trên PostgreSQL và các kịch bản toàn vẹn dữ liệu cốt lõi đạt yêu cầu.

## PHASE 03 — Backend Foundation

Thời gian: Tuần 3–4.

- [ ] Khởi tạo Git Repository.
- [ ] Khởi tạo .NET Solution.
- [ ] Khởi tạo API Project.
- [ ] Khởi tạo Domain Project.
- [ ] Khởi tạo Application Project.
- [ ] Khởi tạo Infrastructure Project.
- [ ] Cấu hình PostgreSQL.
- [ ] Cấu hình EF Core Mapping.
- [ ] Cấu hình ASP.NET Core Identity.
- [ ] Cấu hình JWT.
- [ ] Cấu hình Refresh Token.
- [ ] Xây dựng Tenant Context.
- [ ] Xây dựng Branch Authorization.
- [ ] Tích hợp RLS.
- [ ] Global Exception Handling.
- [ ] OpenAPI Documentation.
- [ ] Logging.
- [ ] Health Check.
- [ ] Kiểm thử Authentication và Authorization.

Điều kiện hoàn thành:

Người dùng đăng nhập, tạo Tenant, chuyển Tenant và truy cập dữ liệu đúng phạm vi quyền.

## PHASE 04 — Product and Inventory Management

Thời gian: Tuần 5–6.

- [ ] Category Management.
- [ ] Product Management.
- [ ] SKU Validation.
- [ ] Branch Management.
- [ ] Branch Permission.
- [ ] Inventory Query.
- [ ] Stock Receipt.
- [ ] Stock Adjustment.
- [ ] Stock Transfer.
- [ ] Stock Event History.
- [ ] Stock Observation.
- [ ] Kiểm thử tồn kho.
- [ ] Giao diện sản phẩm và kho cơ bản.

Điều kiện hoàn thành:

Nhập, chuyển, điều chỉnh và tra cứu tồn kho đúng Tenant, đúng chi nhánh và có lịch sử.

## PHASE 05 — Order Management

Thời gian: Tuần 7–8.

- [ ] Create Draft Order.
- [ ] Update Draft Order.
- [ ] Confirm Order.
- [ ] Stock Reservation.
- [ ] Cancel Order.
- [ ] Release Stock.
- [ ] Ship Order.
- [ ] Idempotency.
- [ ] CSV Import.
- [ ] Duplicate Detection.
- [ ] Order Query.
- [ ] Order Filtering.
- [ ] Concurrency Testing.
- [ ] Giao diện quản lý đơn hàng.

Điều kiện hoàn thành:

Quy trình đơn hàng hoạt động đầy đủ và không bán vượt tồn kho trong kiểm thử đồng thời.

## PHASE 06 — Reporting and Core Frontend

Thời gian: Tuần 9–10.

- [ ] Dashboard API.
- [ ] Sales Report.
- [ ] Inventory Report.
- [ ] Top Products.
- [ ] Branch Report.
- [ ] Channel Report.
- [ ] Authentication UI.
- [ ] Tenant Management UI.
- [ ] Product Management UI.
- [ ] Inventory Management UI.
- [ ] Order Management UI.
- [ ] Reporting UI.
- [ ] Kiểm thử luồng nghiệp vụ End-to-End.

Điều kiện hoàn thành:

Có MVP hoàn chỉnh, người dùng thao tác được nghiệp vụ bán hàng và tồn kho thông qua giao diện.

## PHASE 07 — AI Forecasting Research

Thời gian: Tuần 11–12.

- [ ] Tải và kiểm tra M5 Dataset.
- [ ] Chọn SKU và Store.
- [ ] Làm sạch dữ liệu.
- [ ] Feature Engineering.
- [ ] Temporal Split.
- [ ] Seasonal Naive.
- [ ] Moving Average.
- [ ] XGBoost Training.
- [ ] Rolling-Origin Evaluation.
- [ ] Tính MAE.
- [ ] Tính RMSE.
- [ ] Tính WAPE.
- [ ] Đánh giá nhóm bán chậm.
- [ ] Lưu Model Artifact.
- [ ] Lưu cấu hình thí nghiệm.
- [ ] Viết báo cáo thực nghiệm.

Điều kiện hoàn thành:

Có bảng kết quả dự báo thực tế và có thể chạy lại thí nghiệm.

## PHASE 08 — AI Integration and Replenishment

Thời gian: Tuần 13.

- [ ] Khởi tạo FastAPI Service.
- [ ] Load Model.
- [ ] Prediction Endpoint.
- [ ] AI Health Check.
- [ ] Tích hợp ASP.NET Core.
- [ ] Forecast Persistence.
- [ ] Forecast Dashboard.
- [ ] Cold Start Handling.
- [ ] Replenishment Calculation.
- [ ] Recommendation Explanation.
- [ ] Approval Workflow.
- [ ] Incoming Inventory.
- [ ] Goods Receipt.
- [ ] Mô phỏng Fixed Reorder Point.
- [ ] Mô phỏng Forecast-Based Policy.
- [ ] So sánh kết quả.

Điều kiện hoàn thành:

Người dùng xem được dự báo, hiểu căn cứ đề xuất, duyệt nhập và xác nhận nhận hàng.

## PHASE 09 — Testing and Optimization

Thời gian: Tuần 14.

- [ ] Unit Tests.
- [ ] Integration Tests.
- [ ] Security Tests.
- [ ] Tenant Isolation Tests.
- [ ] Concurrency Tests.
- [ ] Idempotency Tests.
- [ ] Load Testing.
- [ ] SQL Query Analysis.
- [ ] Index Optimization.
- [ ] Kiểm tra lỗi Frontend.
- [ ] Tổng hợp Test Report.

Điều kiện hoàn thành:

Các Business Rule quan trọng có bằng chứng kiểm thử.

## PHASE 10 — Deployment

Thời gian: Tuần 15.

- [ ] Backend Dockerfile.
- [ ] Frontend Dockerfile.
- [ ] AI Dockerfile.
- [ ] Docker Compose.
- [ ] Environment Configuration.
- [ ] Database Initialization.
- [ ] Demo Seed Data.
- [ ] GitHub Actions.
- [ ] Health Check.
- [ ] Hướng dẫn cài đặt.
- [ ] Kiểm tra dựng hệ thống từ môi trường sạch.

Điều kiện hoàn thành:

Có thể dựng toàn bộ hệ thống theo tài liệu hướng dẫn mà không cần chỉnh sửa mã nguồn thủ công.

## PHASE 11 — Thesis Documentation and Defense

Thời gian: Tuần 16.

- [ ] Hoàn thiện báo cáo khóa luận.
- [ ] Hoàn thiện sơ đồ UML.
- [ ] Hoàn thiện ERD.
- [ ] Hoàn thiện API Documentation.
- [ ] Tổng hợp kết quả kiểm thử.
- [ ] Tổng hợp kết quả AI.
- [ ] Tổng hợp kết quả mô phỏng nhập hàng.
- [ ] Trình bày giới hạn nghiên cứu.
- [ ] Chuẩn bị Slide.
- [ ] Chuẩn bị dữ liệu Demo.
- [ ] Chuẩn bị kịch bản bảo vệ.
- [ ] Kiểm tra toàn bộ Repository.

Điều kiện hoàn thành:

Có mã nguồn, tài liệu, kết quả thực nghiệm và hệ thống demo ổn định.

---

# 22. MỨC ĐỘ ƯU TIÊN

## P0 — Bắt buộc

- Authentication.
- Tenant Isolation.
- Branch Authorization.
- Product Management.
- Inventory Management.
- Order Management.
- Stock Reservation.
- Stock Transfer.
- Transaction.
- Concurrency Control.
- CSV Import.
- Reporting.
- AI Forecasting.
- Replenishment Recommendation.
- Unit and Integration Testing.
- Docker Compose.
- Thesis Documentation.

## P1 — Nên có

- Platform Administrator cơ bản.
- Audit Log mở rộng.
- Customer Management.
- Supplier Management.
- Return Management.
- Background Jobs.
- CI/CD.
- Advanced Logging.

## P2 — Mở rộng

- Redis Cache.
- SignalR.
- Prometheus.
- Grafana.
- Quản lý gói SaaS.
- Tích hợp sàn thương mại điện tử.
- Tích hợp vận chuyển.
- AI Business Assistant.

Không triển khai P2 khi P0 chưa hoàn thành.

---

# 23. RỦI RO VÀ BIỆN PHÁP KIỂM SOÁT

| Rủi ro | Biện pháp |
|---|---|
| Phạm vi quá lớn | Ưu tiên P0, giới hạn chức năng mở rộng |
| Thiếu thời gian | Hoàn thành MVP trước khi tích hợp AI |
| Không đủ dữ liệu thực tế | Sử dụng M5 và công bố giới hạn |
| Data Leakage | Temporal Split và kiểm soát Feature |
| Bán vượt tồn kho | Transaction, Locking và Constraint |
| Deadlock | Thứ tự khóa thống nhất và xử lý retry an toàn |
| Rò rỉ dữ liệu Tenant | RLS, Authorization và Integration Tests |
| Logic trùng giữa API và SQL | Phân chia trách nhiệm rõ ràng |
| AI dự báo kém | So sánh Baseline và báo cáo trung thực |
| Không tái lập được thí nghiệm | Lưu Dataset Version, Seed và Configuration |
| Môi trường triển khai khác nhau | Docker Compose |
| Quá phụ thuộc mã nguồn tham khảo | Tự thiết kế nghiệp vụ và ghi nhận nguồn |

---

# 24. DEFINITION OF DONE

Một chức năng chỉ được xem là hoàn thành khi:

- [ ] Đáp ứng Functional Requirement.
- [ ] Tuân thủ Business Rules.
- [ ] Có Validation.
- [ ] Có Authorization phù hợp.
- [ ] Không truy cập chéo Tenant.
- [ ] Có xử lý lỗi.
- [ ] Có kiểm thử phù hợp.
- [ ] Build thành công.
- [ ] Không chứa thông tin bí mật.
- [ ] Có tài liệu API nếu liên quan.
- [ ] Đã được kiểm tra bằng dữ liệu mẫu.
- [ ] Đã commit vào Repository.

Một giai đoạn chỉ được xem là hoàn thành khi đầu ra và điều kiện nghiệm thu của giai đoạn đó được đáp ứng.

---

# 25. CẤU TRÚC BÁO CÁO KHÓA LUẬN

## Chương 1 — Tổng quan đề tài

- Bối cảnh.
- Lý do chọn đề tài.
- Mục tiêu.
- Đối tượng nghiên cứu.
- Phạm vi.
- Phương pháp nghiên cứu.
- Câu hỏi nghiên cứu.
- Đóng góp của đề tài.

## Chương 2 — Cơ sở lý thuyết và hệ thống liên quan

- SaaS.
- Multi-Tenancy.
- Software Architecture.
- Clean Architecture.
- Modular Monolith.
- PostgreSQL.
- Row-Level Security.
- Transaction.
- Concurrency Control.
- Stock Ledger.
- Time Series Forecasting.
- Machine Learning.
- Inventory Replenishment.
- Khảo sát KiotViet, Sapo, Zoho Inventory và các hệ thống liên quan.

## Chương 3 — Phân tích và thiết kế hệ thống

- Functional Requirements.
- Non-functional Requirements.
- Actor.
- Use Case Diagram.
- Use Case Specification.
- Business Rules.
- Activity Diagram.
- Sequence Diagram.
- Class Diagram.
- ERD.
- Data Dictionary.
- System Architecture.
- Security Design.
- API Design.

## Chương 4 — Xây dựng và triển khai hệ thống

- Môi trường phát triển.
- Backend Implementation.
- Frontend Implementation.
- Database Implementation.
- Multi-Tenancy Implementation.
- Order Workflow.
- Inventory Workflow.
- Concurrency Implementation.
- AI Service Integration.
- Deployment.

## Chương 5 — Nghiên cứu và thực nghiệm AI

- Dataset.
- Data Preprocessing.
- Feature Engineering.
- Baseline Models.
- Machine Learning Model.
- Experimental Design.
- Forecast Evaluation.
- Replenishment Simulation.
- Kết quả.
- Phân tích và thảo luận.

## Chương 6 — Kiểm thử và đánh giá

- Test Strategy.
- Unit Testing.
- Integration Testing.
- Security Testing.
- Concurrency Testing.
- Performance Testing.
- Acceptance Testing.
- Kết quả kiểm thử.
- Đánh giá mục tiêu nghiên cứu.

## Chương 7 — Kết luận và hướng phát triển

- Kết quả đạt được.
- Đóng góp kỹ thuật.
- Hạn chế.
- Bài học kinh nghiệm.
- Hướng phát triển.

Cấu trúc báo cáo sẽ được điều chỉnh theo biểu mẫu chính thức của trường.

---

# 26. KỊCH BẢN DEMO BẢO VỆ

## Demo 01 — Multi-Tenancy

- Tạo doanh nghiệp A và B.
- Hai doanh nghiệp cùng sử dụng SKU SP01.
- Tạo tồn kho khác nhau.
- Thực hiện đơn hàng tại A.
- Chứng minh tồn kho B không thay đổi.
- Kiểm tra truy cập chéo Tenant.

## Demo 02 — Multi-Warehouse

- Tạo hai chi nhánh.
- Nhập hàng vào kho A.
- Chuyển hàng từ A sang B.
- Kiểm tra số dư từng kho.
- Kiểm tra tổng tồn doanh nghiệp.
- Xem lịch sử biến động.

## Demo 03 — Order Management

- Tạo đơn nháp.
- Xác nhận đơn.
- Kiểm tra lượng giữ.
- Xuất hàng.
- Kiểm tra tồn thực tế.
- Kiểm tra báo cáo hàng đã xuất.

## Demo 04 — Concurrent Reservation

- Chuẩn bị một sản phẩm cuối.
- Gửi hai yêu cầu xác nhận đồng thời.
- Chứng minh chỉ một đơn thành công.
- Kiểm tra Stock Ledger.
- Chứng minh không bán vượt tồn kho.

## Demo 05 — CSV Idempotency

- Nhập tệp CSV chứa nhiều dòng sản phẩm.
- Kiểm tra đơn hàng được tạo.
- Nhập lại cùng tệp.
- Chứng minh không tạo đơn trùng.

## Demo 06 — AI Forecasting

- Chọn SKU và chi nhánh có dữ liệu mẫu.
- Hiển thị lịch sử bán.
- Hiển thị dự báo 7 ngày.
- Trình bày kết quả so sánh mô hình.
- Giải thích các chỉ số đánh giá.

## Demo 07 — Replenishment

- Hiển thị tồn khả dụng.
- Hiển thị nhu cầu dự báo.
- Hiển thị hàng đang về.
- Hiển thị đề xuất nhập.
- Giải thích số lượng đề xuất.
- Duyệt đề xuất.
- Xác nhận nhận hàng.
- Chứng minh tồn chỉ tăng khi nhận hàng.

## Demo 08 — Software Quality

- Trình bày kết quả Unit Test.
- Trình bày Integration Test.
- Trình bày Security Test.
- Trình bày kết quả k6.
- Trình bày khả năng triển khai Docker Compose.

---

# 27. SẢN PHẨM BÀN GIAO

- [ ] Backend ASP.NET Core.
- [ ] Frontend React TypeScript.
- [ ] PostgreSQL Database Schema.
- [ ] Database Migration.
- [ ] AI Service FastAPI.
- [ ] Model Artifact.
- [ ] Dataset Preparation Scripts.
- [ ] Forecasting Experiment Scripts.
- [ ] Replenishment Simulation Scripts.
- [ ] Unit Tests.
- [ ] Integration Tests.
- [ ] Concurrency Tests.
- [ ] Load Testing Scripts.
- [ ] Test Report.
- [ ] AI Experiment Report.
- [ ] SRS.
- [ ] UML Diagrams.
- [ ] ERD.
- [ ] Data Dictionary.
- [ ] API Documentation.
- [ ] Docker Compose.
- [ ] README.
- [ ] Installation Guide.
- [ ] User Guide.
- [ ] Demo Seed Data.
- [ ] Báo cáo khóa luận.
- [ ] Slide bảo vệ.

---

# 28. TIÊU CHÍ HOÀN THÀNH KHÓA LUẬN

Khóa luận được xem là đạt mục tiêu kỹ thuật khi:

1. Hệ thống hỗ trợ nhiều Tenant trên cùng nền tảng.
2. Dữ liệu được cô lập đúng Tenant và chi nhánh.
3. Quản lý được sản phẩm và tồn kho đa kho.
4. Quản lý được đơn hàng từ nhiều kênh.
5. Không bán vượt tồn kho trong các kịch bản kiểm thử.
6. Không phát sinh giao dịch trùng khi gửi lại yêu cầu.
7. Lịch sử tồn kho có khả năng truy vết.
8. Hệ thống có báo cáo bán hàng và tồn kho.
9. Có mô hình dự báo nhu cầu hoạt động.
10. Có kết quả so sánh với mô hình đối chứng.
11. Có đề xuất nhập hàng giải thích được.
12. Có kết quả mô phỏng chính sách nhập hàng.
13. Có bằng chứng kiểm thử chức năng và bảo mật.
14. Có kết quả đánh giá hiệu năng.
15. Có thể dựng hệ thống bằng Docker Compose.
16. Có tài liệu kỹ thuật và báo cáo khóa luận đầy đủ.

Không yêu cầu mô hình AI phải luôn vượt mọi Baseline. Nếu kết quả không cải thiện, cần phân tích nguyên nhân và báo cáo trung thực.

---

# 29. TÀI LIỆU THAM KHẢO KỸ THUẬT

- ASP.NET Core: https://learn.microsoft.com/aspnet/core/
- Entity Framework Core: https://learn.microsoft.com/ef/core/
- PostgreSQL: https://www.postgresql.org/docs/
- React: https://react.dev/
- FastAPI: https://fastapi.tiangolo.com/
- Scikit-learn: https://scikit-learn.org/
- XGBoost: https://xgboost.readthedocs.io/
- M5 Methods: https://github.com/Mcompetitions/M5-methods
- Docker: https://docs.docker.com/
- k6: https://grafana.com/docs/k6/
- Clean Architecture: https://github.com/jasontaylordev/CleanArchitecture
- Modular Monolith: https://github.com/kgrzybek/modular-monolith-with-ddd
- Finbuckle MultiTenant: https://github.com/Finbuckle/Finbuckle.MultiTenant
- Odoo: https://github.com/odoo/odoo

Các tài liệu và repository được sử dụng để nghiên cứu kỹ thuật, không thay thế phần thiết kế và triển khai độc lập của khóa luận.

Báo cáo cuối cùng cần bổ sung tài liệu khoa học liên quan đến dự báo chuỗi thời gian, quản lý tồn kho và các phương pháp thực nghiệm.

---

# 30. NGUYÊN TẮC PHÁT TRIỂN XUYÊN SUỐT

1. Đây là khóa luận tốt nghiệp ngành Kỹ thuật phần mềm, không phải dự án thương mại.
2. Ưu tiên tính đúng đắn của nghiệp vụ hơn số lượng chức năng.
3. Ưu tiên tính nhất quán và bảo mật dữ liệu.
4. Không triển khai công nghệ chỉ để tăng độ phức tạp.
5. Không thay đổi kiến trúc tùy tiện khi chưa phân tích ảnh hưởng.
6. Không viết lại toàn bộ phần đã hoạt động nếu không có lý do kỹ thuật.
7. Không sử dụng dữ liệu giả làm kết quả thực nghiệm.
8. Không đánh dấu hoàn thành khi chưa có bằng chứng kiểm thử.
9. Không sao chép nguyên dự án có sẵn.
10. Mọi chức năng quan trọng phải có khả năng giải thích khi bảo vệ.
11. AI phải giải quyết bài toán nghiệp vụ cụ thể.
12. Mọi kết luận nghiên cứu phải dựa trên kết quả thực nghiệm.
13. Mọi thay đổi phạm vi phải được cập nhật vào tài liệu.
14. Hoàn thành nghiệp vụ cốt lõi trước khi phát triển chức năng mở rộng.

---

# 31. TRẠNG THÁI HIỆN TẠI VÀ BƯỚC TIẾP THEO

## Hiện trạng

- Backend ASP.NET Core, Swagger, frontend React, AI service và PostgreSQL chạy cùng Docker Compose. Dữ liệu và tài khoản ứng dụng được tạo qua nghiệp vụ đăng ký và nhập liệu.
- Tồn kho hiển thị số thực có, đang giữ và có thể bán. Đơn đã xuất được tổng hợp theo ngày tại từng chi nhánh.
- Tổng quan chi nhánh hiển thị doanh thu hôm nay, doanh thu 7 ngày theo kênh, hàng chờ xuất có phân trang và cảnh báo theo tồn khả dụng. Người dùng có thể mở đơn để xuất, xem dự báo hoặc nhập kho trực tiếp từ cảnh báo.
- Chủ doanh nghiệp dùng màn hình Nhân viên để cấp, sửa và thu hồi quyền bán hàng và quản lý kho của tài khoản đã đăng ký tại từng chi nhánh.
- Màn hình Tồn kho đọc dự báo, giải thích đề xuất nhập và hỗ trợ duyệt, nhận hàng. Nguồn PostgreSQL phục vụ cửa hàng. M5 phục vụ thí nghiệm.

## Công việc tiếp theo

1. Đo sai số dự báo trên M5, ghi lại kỳ đánh giá, mô hình và kết quả so sánh baseline.
2. So sánh chính sách nhập theo dự báo với ngưỡng cố định bằng số ngày hết hàng và tồn kho trung bình.
3. Hoàn thiện minh chứng cô lập doanh nghiệp, đặt giữ sản phẩm cuối đồng thời và báo cáo khóa luận.

---

**END OF PROJECT SPECIFICATION**
