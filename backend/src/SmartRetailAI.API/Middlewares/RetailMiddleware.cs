using Npgsql;
using SmartRetailAI.BuildingBlocks.Application;
using SmartRetailAI.BuildingBlocks.Domain;

namespace SmartRetailAI.API.Middlewares;

internal sealed class RetailMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await next(ctx);
        }
        catch (BusinessRuleException e)
        {
            await Failure(ctx, StatusCodes.Status400BadRequest, "Vi phạm quy tắc nghiệp vụ", e.Message);
        }
        catch (ApplicationFailure e)
        {
            var (status, title) = e.Kind switch
            {
                BuildingBlocks.Application.Failure.NotFound => (StatusCodes.Status404NotFound, "Không tìm thấy dữ liệu"),
                BuildingBlocks.Application.Failure.Forbidden => (StatusCodes.Status403Forbidden, "Không có quyền truy cập"),
                BuildingBlocks.Application.Failure.Conflict => (StatusCodes.Status409Conflict, "Xung đột dữ liệu"),
                _ => (StatusCodes.Status500InternalServerError, "Lỗi hệ thống")
            };
            await Failure(ctx, status, title, e.Message);
        }
        catch (PostgresException e) when (e.SqlState is "42501" or "23505" or "23503" or "23514" or "P0001" or "22003" or "40P01" or "40001")
        {
            var (code, title, message) = e.SqlState switch
            {
                "42501" => (StatusCodes.Status403Forbidden, "Không có quyền truy cập", "Bạn chưa được cấp quyền thao tác tại chi nhánh này."),
                "23505" => (StatusCodes.Status409Conflict, "Dữ liệu trùng lặp", "Mã giao dịch hoặc mã đơn đã tồn tại."),
                "23503" => (StatusCodes.Status400BadRequest, "Tham chiếu không hợp lệ", "Sản phẩm hoặc chứng từ không hợp lệ."),
                "23514" when e.TableName == "stock_balance" => (StatusCodes.Status409Conflict, "Không đủ tồn kho", "Kho không đủ hàng có thể bán."),
                "23514" or "22003" => (StatusCodes.Status400BadRequest, "Giá trị không hợp lệ", "Giá trị vượt phạm vi cho phép."),
                "P0001" => (StatusCodes.Status409Conflict, "Trạng thái không hợp lệ", "Trạng thái hiện tại của đơn không cho phép thao tác này."),
                _ => (StatusCodes.Status409Conflict, "Xung đột đồng thời", "Giao dịch vừa thay đổi. Vui lòng tải lại và thử lại.")
            };
            await Failure(ctx, code, title, message);
        }
    }

    private static Task Failure(HttpContext ctx, int code, string title, string detail) =>
        Results.Problem(detail: detail, statusCode: code, title: title).ExecuteAsync(ctx);
}
