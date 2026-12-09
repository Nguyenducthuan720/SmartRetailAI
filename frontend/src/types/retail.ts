export type Tenant = { id: string; name: string }
export type Branch = Tenant & { canSell: boolean; canStock: boolean }
export type Product = Tenant & { sku: string; active: boolean; onHand: number; reserved: number; available: number }
export type Order = { id: string; externalRef: string | null; channel: string; status: string; createdAt: string; total: number }
export type Detail = { order: Order; lines: { name: string; sku: string; quantity: number; unitPrice: number }[] }
export type Revenue = { day: string; channel: string; orders: number; total: number }
