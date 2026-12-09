export const channels: Record<string, string> = { website: 'Website', facebook: 'Facebook', tiktok: 'TikTok', zalo: 'Zalo' }
export const statuses: Record<string, string> = { draft: 'Đơn nháp', confirmed: 'Đã giữ hàng', cancelled: 'Đã hủy', shipped: 'Đã xuất kho' }
export const money = (value: number) => new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' }).format(value)
export const dayVN = () => new Intl.DateTimeFormat('sv-SE', { timeZone: 'Asia/Ho_Chi_Minh', year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date())
