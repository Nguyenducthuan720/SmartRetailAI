# Phần 2 · Thiết kế dữ liệu PostgreSQL

Một chi nhánh đồng thời là một địa điểm lưu kho trong bản đầu. Nếu doanh nghiệp A có hai chi nhánh cùng bán SP01, danh mục có một sản phẩm và sổ tồn có tối đa hai dòng cho sản phẩm đó. Doanh nghiệp B có thể dùng lại mã SP01. Khóa ngoại mang cả mã doanh nghiệp để một chứng từ của A chỉ tham chiếu được dữ liệu của A.

## Sơ đồ quan hệ thực thể (ERD)

[Mở sơ đồ quan hệ thực thể](erd.md).

Khi ghi một biến động vào `stock_event`, PostgreSQL cập nhật `stock_balance` của cùng doanh nghiệp, kho và sản phẩm trong cùng giao dịch. Một phiếu chuyển có một dòng sự kiện và tác động đến hai số dư.

## Từ điển dữ liệu

Trong các bảng nghiệp vụ, `tenant_id` là UUID của doanh nghiệp. Các cột định danh đối tượng và người dùng có kiểu UUID. Số lượng giao dịch tính theo đơn vị nguyên, giá bán dùng VND, thời điểm nghiệp vụ dùng `timestamptz`. Định nghĩa đầy đủ các kiểu, khóa và điều kiện kiểm tra nằm trong [lược đồ SQL](../../database/001-schema.sql).

| Bảng | Khóa chính | Ý nghĩa các trường |
| --- | --- | --- |
| `tenant` | `id` | `name` là tên doanh nghiệp. Đây là phạm vi sở hữu dữ liệu. |
| `member` | `tenant_id, subject` | `subject` là định danh tài khoản sau xác thực. `is_owner` cho chủ doanh nghiệp quyền trên mọi chi nhánh trong doanh nghiệp đó. |
| `branch` | `tenant_id, id` | `name` là tên chi nhánh. `id` cũng định danh kho mặc định của chi nhánh. |
| `branch_access` | `tenant_id, branch_id, subject` | `can_sell` cho phép xử lý đơn. `can_manage_stock` cho phép xuất hàng, quản lý kho và duyệt nhập. Một nhân viên có thể có cả hai quyền. |
| `category` | `tenant_id, id` | `name` là tên danh mục, duy nhất trong doanh nghiệp. |
| `product` | `tenant_id, id` | `sku` là mã hàng duy nhất trong doanh nghiệp, `name` là tên hiển thị. `category_id` là danh mục tùy chọn, `is_active` ghi trạng thái kinh doanh. `default_lead_days` là thời gian giao mặc định tính theo ngày. NULL nghĩa là cần xác định thời gian giao trước khi lập đề xuất. |
| `promotion` | `tenant_id, id` | `branch_id, product_id` xác định phạm vi. `starts_on, ends_on` là ngày đầu và cuối chương trình, tính cả hai ngày. Nhiều chương trình có thể trùng ngày. |
| `sales_order` | `tenant_id, id` | `branch_id` là kho xuất. `channel` nhận facebook, tiktok, zalo hoặc website. `source` ghi cách tạo manual hoặc csv. `external_ref` là mã đơn gốc, bắt buộc với CSV. `status`, `created_at`, `shipped_at` ghi trạng thái, thời điểm tạo và thời điểm xuất. |
| `sales_line` | `tenant_id, branch_id, order_id, product_id` | Mỗi SKU xuất hiện một lần trên một đơn. `quantity` là số lượng dương. `unit_price` là đơn giá bán được lưu tại giao dịch. |
| `stock_balance` | `tenant_id, branch_id, product_id` | `on_hand` là tồn thực tế, `reserved` là lượng giữ, `available` được PostgreSQL tính bằng hiệu hai cột này. Sản phẩm chưa phát sinh giao dịch tại một kho có tồn bằng 0 khi hiển thị. |
| `stock_event` | `tenant_id, id` | `branch_id, product_id, kind, quantity` mô tả biến động. `to_branch_id` dành cho chuyển kho. `order_id` hoặc `replenishment_id` liên kết chứng từ tương ứng. `actor, occurred_at, note` ghi người, thời điểm và lý do. Kiểm kê dùng chênh lệch có dấu và bắt buộc có lý do. |
| `stock_observation` | `tenant_id, branch_id, product_id, event_id` | Sau mỗi giao dịch, ghi `available` tại `observed_at` khi đã khóa số dư. `sequence_no` xác định thứ tự nếu trùng thời điểm. Chuyển kho ghi một quan sát cho mỗi kho. |
| `forecast` | `tenant_id, branch_id, product_id, as_of, model_version` | Một lần lập dự báo cho một chuỗi bán hàng. `as_of` là ngày chốt dữ liệu, `model_version` định danh phiên bản mô hình hoặc đối chứng, `created_at` là thời điểm ghi kết quả. |
| `forecast_day` | Khóa của `forecast` và `forecast_date` | Mỗi ngày tương lai có một giá trị `predicted_units`. Có thể lưu hai phân vị `p10, p90` nếu mô hình đã ước lượng được. Bản đầu đánh giá 7 ngày; kỳ phục vụ nhập hàng được kéo dài theo thời gian giao. |
| `replenishment` | `tenant_id, branch_id, product_id, id` | `as_of, model_version` liên kết dự báo. `coverage_days, lead_days` ghi số ngày cần bảo đảm hàng và số ngày giao. `forecast_demand, safety_stock, available_snapshot, inbound_snapshot` lưu căn cứ tính. `order_by, quantity, reason, created_at` ghi ngày nên đặt, số lượng, lý do và thời điểm đề xuất. `status, approved_by, expected_on` theo dõi phê duyệt và ngày dự kiến nhận. |

## Dữ liệu ngày cho AI

View `retail.daily_sales_aggregations` trả một dòng cho mỗi doanh nghiệp, chi nhánh, SKU và ngày kinh doanh đã kết thúc theo múi giờ Việt Nam. Chuỗi bắt đầu từ ngày đầu có bằng chứng tại kho đó (quan sát tồn, đơn đã xuất hoặc ngày bắt đầu khuyến mãi) và kết thúc ở ngày hôm qua. View áp dụng quyền đọc của người đang truy vấn.

| Trường | Ý nghĩa |
| --- | --- |
| `total_sold_qty` | Tổng số đơn vị đã xuất. Ngày nằm trong chuỗi nhưng không có đơn xuất nhận giá trị 0. |
| `avg_selling_price` | Tổng giá trị các dòng đã xuất chia cho tổng lượng đã xuất. Ngày bán 0 đơn vị có giá trị NULL. |
| `is_promo_day` | Đúng khi ngày nằm trong ít nhất một chương trình đã đăng ký cho SKU tại kho, kể cả ngày không có đơn. |
| `stockout_hours` | Tổng thời gian tồn có thể bán bằng 0 trong ngày, tính cả phần giờ lẻ. Giá trị 0 chỉ dùng khi có đủ quan sát và suốt ngày còn hàng. Ngày bắt đầu theo dõi giữa chừng hoặc chưa có lịch sử nhận NULL. |

Ví dụ giữ món cuối lúc 22 giờ thứ Hai và có hàng bán lại lúc 3 giờ thứ Ba sẽ cho 2 giờ hết hàng thứ Hai và 3 giờ thứ Ba, nếu hệ thống đã theo dõi đủ cả hai ngày. Với M5, bước chuẩn bị dữ liệu giữ `stockout_hours` ở NULL khi thiếu lịch sử kho. Thời gian giao và tồn đầu kỳ dùng trong mô phỏng phải được ghi là giả định.

## Căn cứ đề xuất nhập

Tại ngày lập dự báo, dịch vụ AI chọn số ngày cần bảo đảm hàng (`coverage_days`) ít nhất bằng thời gian giao. Dịch vụ cung cấp tồn có thể bán, mức tồn an toàn, lượng đã đặt có thể nhận kịp nhu cầu và lý do. SQL kiểm tra có đủ dự báo cho từng ngày liên tiếp của kỳ, cộng nhu cầu và tính lượng cần đặt. Nếu kết quả dương, số lượng được làm tròn lên theo đơn vị nguyên.

Ví dụ nhu cầu dự báo 20, dự phòng 3, còn có thể bán 8 và có 5 đang về kịp kỳ thì đề xuất nhập **10 đơn vị**. Nếu nhà cung cấp giao sau 10 ngày mà chỉ có 7 ngày dự báo, SQL từ chối đề xuất. Phần 5 sẽ tính ngày nên đặt bằng cách đối chiếu tồn dự kiến từng ngày với lịch hàng về và thời gian giao. Lược đồ lưu ngày này trong `order_by` để người quản lý tra lại.

## Vòng đời đơn hàng và tồn kho

| Thao tác | Chuyển trạng thái | Tác động đến từng dòng hàng |
| --- | --- | --- |
| Tạo hoặc nhập đơn | Tạo `draft` | Chỉ đơn nháp được thêm, sửa, xóa dòng. |
| Xác nhận | `draft → confirmed` | Ghi `reserve`, tăng lượng giữ. Nếu bất kỳ SKU nào thiếu hàng, toàn bộ lần xác nhận được hoàn tác. |
| Hủy | `draft → cancelled` hoặc `confirmed → cancelled` | Đơn đã xác nhận sinh `release` để trả lượng giữ. |
| Xuất | `confirmed → shipped` | Ghi `ship`, giảm cả tồn thực tế và lượng giữ, lưu thời điểm xuất. |

Ví dụ kho có 5 SP01. Khi xác nhận đơn mua 2, kho vẫn có 5 sản phẩm thực tế và còn 3 có thể bán. Khi xuất đơn, kho có 3 sản phẩm thực tế, 0 đang giữ và 3 có thể bán. Kết quả trả về khi thử lại cùng trạng thái không phát sinh thêm biến động.

- **Nhập CSV.** Gom các dòng theo doanh nghiệp, kênh và mã đơn gốc. Tạo đầu đơn và các dòng trong một giao dịch. Dùng `INSERT ... ON CONFLICT (tenant_id, channel, external_ref) DO NOTHING RETURNING id`. Chỉ ghi các dòng khi vừa tạo được đầu đơn. Nếu mã đã tồn tại, báo trùng. Việc đọc tệp và thông báo lỗi từng đơn thuộc phần 3.
- **Hai nhân viên cùng chốt đơn.** PostgreSQL khóa số dư theo kho và SKU trước khi cập nhật. Hai giao dịch cùng giữ một món cuối sẽ tuần tự kiểm tra cùng số dư. Điều kiện `on_hand >= reserved >= 0` làm giao dịch thiếu hàng thất bại. API cần chuyển lỗi này thành thông báo thiếu hàng cho người bán.
- **Nhập và chuyển kho.** Nhập tay dùng sự kiện `receipt`. Chuyển kho dùng `transfer` với kho nguồn, kho đích khác nhau và quyền quản lý cả hai kho. Khi gửi lại yêu cầu thủ công, dùng cùng UUID sự kiện để phát hiện trùng. Tài khoản ứng dụng chỉ được thêm biến động và đọc số dư.
- **Báo cáo.** Cộng `quantity × unit_price` của các đơn `shipped`, nhóm theo ngày xuất tại múi giờ kinh doanh, chi nhánh và kênh. Phần demo dùng múi giờ `Asia/Ho_Chi_Minh`.
- **Đặt hàng theo dự báo.** Mỗi đề xuất dành cho một SKU và một lần nhận đủ. Duyệt từ `proposed` sang `ordered` sẽ ghi người duyệt, yêu cầu ngày dự kiến nhận và đưa lượng đặt vào hàng đang về. Khi chuyển sang `received`, hệ thống mới sinh `receipt`. Khi tính đề xuất, chọn hàng đang về phù hợp với ngày cần hàng. Các đề xuất `proposed` hoặc `ordered` có thể chuyển sang `cancelled` trước khi nhận.
- **Dữ liệu M5.** Dữ liệu huấn luyện đặt trong `datasets/`. Dịch vụ AI của phần 4–5 sẽ ghi kết quả dự báo gắn với đúng doanh nghiệp, SKU và chi nhánh. Các đơn bán thực tế cung cấp lịch sử riêng cho từng doanh nghiệp.

## Phân quyền và giao dịch của API

Phần 3 sẽ dùng ASP.NET Core Identity với khóa người dùng UUID liên kết với `member.subject`. Mỗi giao dịch của backend dùng tài khoản ứng dụng thông thường, tách khỏi tài khoản sở hữu lược đồ. Sau khi xác thực người dùng, backend đặt hai tham số trong **phạm vi giao dịch**. Dùng tham số truy vấn của trình điều khiển cho các giá trị UUID.

```sql
BEGIN;
SELECT set_config('retail.tenant_id', $1, true), set_config('retail.subject', $2, true);
-- Đọc hoặc ghi dữ liệu nghiệp vụ tại đây.
COMMIT;
```

`$1` là doanh nghiệp đang thao tác, `$2` là định danh tài khoản đã xác thực. Chính sách bảo mật theo dòng (RLS) tra thành viên và quyền chi nhánh. Mỗi giao dịch mới trên kết nối dùng lại phải đặt lại ngữ cảnh. Dùng tài khoản ứng dụng không sở hữu bảng và không có thuộc tính SUPERUSER hoặc BYPASSRLS. Backend giữ kết nối và là bên thiết lập ngữ cảnh.

Dịch vụ `setup` của Docker Compose nạp [001-schema.sql](../../database/001-schema.sql) vào PostgreSQL mới, chuẩn bị schema xác thực và cấp quyền cho hai role `smartretail_app` và `retail_ai`. Ứng dụng bắt đầu với dữ liệu nghiệp vụ trống. Xem [hướng dẫn triển khai](../09-deployment/03-ban-hang.md).
