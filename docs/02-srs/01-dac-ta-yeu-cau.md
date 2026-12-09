# Phần 1 · Đặc tả yêu cầu bản đầu

SmartRetailAI phục vụ doanh nghiệp bán lẻ nhận đơn qua Facebook, TikTok, Zalo và website. Nhân viên cần biết còn bao nhiêu hàng để nhận đơn. Chủ doanh nghiệp cần xem hàng đang ở chi nhánh nào và quyết định nhập thêm trước khi hết hàng.

## Phạm vi đã chốt

- Một doanh nghiệp có một hoặc nhiều chi nhánh. Mỗi chi nhánh có một kho mặc định. Một mã hàng (SKU) có thể bán tại nhiều chi nhánh với số tồn riêng.
- Mỗi đơn thuộc một doanh nghiệp, có một kênh bán và một chi nhánh xuất hàng. Các kênh cùng dùng lượng hàng có thể bán của chi nhánh đã chọn.
- Nhân viên tạo đơn bằng biểu mẫu hoặc nhập CSV. Tích hợp trực tiếp API của từng kênh dành cho giai đoạn mở rộng.
- Báo cáo thể hiện doanh thu thực tế theo ngày, kênh và chi nhánh. Phần AI dự báo số lượng bán theo SKU tại từng chi nhánh và hỗ trợ quyết định nhập hàng.

## Người sử dụng

| Người sử dụng | Công việc cần thực hiện |
| --- | --- |
| Chủ doanh nghiệp | Quản lý chi nhánh, cấp quyền cho nhân viên, xem tồn kho, đơn hàng và doanh thu trong doanh nghiệp của mình. |
| Nhân viên bán hàng | Tạo, nhập, xác nhận và hủy đơn trong phạm vi chi nhánh được phân quyền. |
| Người phụ trách kho và nhập hàng | Nhận hàng, xuất hàng, chuyển kho, kiểm kê và duyệt đề xuất nhập trong phạm vi được giao. |

Một người có thể đảm nhận nhiều công việc. Mọi truy vấn, báo cáo, tệp nhập và kết quả dự báo đều phải tuân theo quyền của doanh nghiệp và chi nhánh.

## Quy tắc nghiệp vụ và tiêu chí nghiệm thu

| Mã | Quy tắc | Tình huống nghiệm thu |
| --- | --- | --- |
| DN-01 | Mã hàng, đơn và số tồn thuộc về từng doanh nghiệp. | A và B cùng dùng SKU SP01. Khi A bán hàng, tồn của B giữ nguyên. Tài khoản A bị từ chối khi dùng mã đơn của B để đọc hoặc sửa đơn. |
| CN-01 | Chủ doanh nghiệp xem được từng kho và tổng tồn. Nhân viên chỉ thao tác tại chi nhánh được cấp quyền. | Hai kho có lần lượt 3 và 7 sản phẩm. Chủ xem được tổng 10. Nhân viên chỉ được giao kho thứ nhất không thể xuất hàng ở kho thứ hai. |
| DH-01 | Đơn nhập từ tệp có mã đơn gốc. Doanh nghiệp, kênh và mã đơn gốc xác định một đơn. Các dòng sản phẩm có chung định danh này thuộc cùng đơn. | Nhập tệp có một đơn gồm hai SKU rồi nhập lại tệp. Hệ thống giữ một đơn với đủ hai dòng hàng, báo trùng và không giữ hàng thêm. |
| TK-01 | Tồn có thể bán bằng tồn thực tế trừ lượng đang giữ cho đơn. Đơn nháp chưa giữ hàng. Xác nhận đơn chỉ thành công khi giữ đủ tất cả các dòng hàng tại kho đã chọn. | Kho còn một SP01. Hai nhân viên đồng thời xác nhận hai đơn khác kênh, mỗi đơn mua một SP01. Chỉ một đơn thành công, tồn thực tế vẫn là 1 và tồn có thể bán bằng 0. Nếu một đơn thiếu một SKU thì toàn bộ đơn vẫn ở trạng thái nháp. |
| TK-02 | Hủy đơn đã xác nhận sẽ giải phóng lượng đã giữ. Khi xuất đơn đã xác nhận, cả tồn thực tế và lượng giữ giảm tương ứng. Mỗi lần chuyển trạng thái chỉ có hiệu lực một lần. | Bắt đầu với 5 sản phẩm và xác nhận đơn mua 2. Nếu hủy thì còn 5 có thể bán. Nếu xuất thì còn 3 có thể bán và lượng giữ bằng 0. Gửi lại thao tác xuất không làm giảm tồn lần nữa. |
| TK-03 | Nhập, xuất, chuyển và điều chỉnh khi kiểm kê đều có lịch sử theo SKU, kho, số lượng, người thực hiện và thời điểm. Chỉ hàng có thể bán mới được chuyển đi. | Chuyển xong 2 sản phẩm từ A sang B thì A giảm 2, B tăng 2 và tổng tồn doanh nghiệp giữ nguyên. Người quản lý tra lại được hai biến động theo cùng phiếu chuyển. |
| BC-01 | Báo cáo bán hàng cộng giá trị các dòng hàng đã xuất theo ngày xuất, kênh và chi nhánh. | Một đơn đã xuất có 2 sản phẩm với đơn giá bán 100.000 đồng, một đơn cùng giá trị bị hủy trước khi xuất. Báo cáo của kênh và chi nhánh tương ứng ghi 200.000 đồng. |
| AI-01 | Dự báo lượng bán cho 7 ngày kế tiếp ở cấp SKU và chi nhánh. | Với một ngày lập dự báo, người dùng xem được 7 giá trị theo ngày, tổng kỳ và chi nhánh áp dụng. Chỉ thông tin có tại ngày lập dự báo được dùng để tính. |
| AI-02 | Tổng hợp dữ liệu cho từng ngày đã kết thúc theo SKU và chi nhánh, gồm lượng bán, giá bán bình quân, lịch khuyến mãi và số giờ hết hàng khả dụng. | Một ngày khuyến mãi có 0 đơn xuất vẫn có dòng dữ liệu. Nếu chỉ bắt đầu quan sát kho giữa ngày, số giờ hết hàng của ngày đó là NULL. |
| NH-01 | Đề xuất nhập thể hiện lượng cần nhập, thời điểm cần đặt, tồn có thể bán, hàng đang về, thời gian giao và nhu cầu dự kiến. Người phụ trách duyệt trước khi đặt hàng. | Với 5 đơn vị có thể bán, dự kiến bán 8 trước lần giao kế tiếp và không có hàng đang về, hệ thống chỉ ra nguy cơ thiếu 3 đơn vị trước khi hàng mới đến. Duyệt đặt hàng không làm tăng tồn thực tế. Tồn chỉ tăng khi kho nhận hàng. |
| NH-02 | Lưu căn cứ giải thích lượng đề xuất gồm kỳ cần bảo đảm hàng, dự báo đủ từng ngày, tồn an toàn, tồn có thể bán và lượng đang về kịp kỳ. | Nhu cầu 20, tồn an toàn 3, còn có thể bán 8, đang về 5 thì đề xuất 10. Với thời gian giao 10 ngày, hệ thống yêu cầu bổ sung dự báo nếu mới có 7 ngày. |

## Thí nghiệm dự báo và nhập hàng

Dùng lịch sử bán lẻ công khai của Walmart từ cuộc thi M5. Mã cửa hàng tương ứng với chi nhánh, mã mặt hàng tương ứng với SKU. Dữ liệu mẫu gồm hai doanh nghiệp để kiểm thử phân quyền sẽ được tạo riêng. [Dữ liệu và tài liệu gốc của M5](https://github.com/Mcompetitions/M5-methods)

1. Chọn khoảng 50 SKU tại hai cửa hàng, gồm hàng bán đều và bán chậm. Chọn mẫu dựa trên giai đoạn huấn luyện và lưu danh sách để có thể lặp lại thí nghiệm.
2. Dành các tuần cuối để đánh giá theo thứ tự thời gian. Tại từng mốc, dự báo 7 ngày tiếp theo. So sánh mô hình học máy với cách dùng số lượng bán của cùng thứ tuần trước. Báo cáo sai số tuyệt đối trung bình theo đơn vị sản phẩm, kèm kết quả riêng của nhóm hàng bán chậm.
3. Mô phỏng hai chính sách nhập hàng trên cùng chuỗi bán, tồn đầu kỳ, lịch xét nhập và thời gian giao. Chính sách đối chứng đặt hàng khi chạm ngưỡng cố định. Chính sách còn lại dùng dự báo để tính mức cần bổ sung. Cả hai đều tính hàng đang về để tránh đặt trùng.
4. Báo cáo đồng thời tỷ lệ đáp ứng (số đơn vị giao được chia cho số đơn vị được yêu cầu) và tồn cuối ngày trung bình. So sánh ở mức tồn tương đương hoặc mức đáp ứng tương đương để thấy chi phí đánh đổi.

M5 ghi nhận số lượng đã bán. Trong mô phỏng, lượng bán quan sát được dùng làm đại diện cho nhu cầu. Các ngày hết hàng có thể làm đại lượng này thấp hơn nhu cầu thực. Tồn đầu kỳ, thời gian giao và ngưỡng nhập là tham số giả lập cần công bố cùng kết quả. Kết luận thực nghiệm áp dụng cho mẫu đã chọn.

## Thứ tự triển khai

| Phần | Đầu ra | Mốc kiểm tra |
| --- | --- | --- |
| 1. Chốt yêu cầu | Tài liệu này | Có quy tắc, tình huống nghiệm thu và cách đánh giá phần AI. |
| 2. Thiết kế dữ liệu | ERD, từ điển dữ liệu và ràng buộc PostgreSQL | Lần theo được một đơn từ doanh nghiệp, kênh bán, chi nhánh tới từng lần giữ và xuất hàng. |
| 3. Bán hàng và kho | API ASP.NET Core và giao diện React cho quy trình bán, nhập, chuyển kho và báo cáo | Thử được hai doanh nghiệp dùng trùng SKU, nhập lại CSV và hai nhân viên cùng mua sản phẩm cuối. |
| 4. Thực nghiệm AI | Dữ liệu M5 đã chuẩn bị, dự báo đối chứng, mô hình học máy và bảng kết quả | Chạy lại được thí nghiệm và so sánh sai số trên cùng kỳ kiểm tra. |
| 5. Hỗ trợ nhập hàng | Dịch vụ FastAPI, màn hình đề xuất nhập và kết quả mô phỏng | Giải thích được một đề xuất nhập và đo được tác động đến tồn kho, tỷ lệ đáp ứng. |
| 6. Kiểm thử và bàn giao | Kịch bản kiểm thử, cấu hình chạy, giám sát và hướng dẫn demo | Dựng được hệ thống và tái hiện các tình huống nghiệm thu từ dữ liệu mẫu. |
