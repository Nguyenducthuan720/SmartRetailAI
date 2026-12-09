import { useState } from 'react'
import type { Branch, Product } from '../../types/retail'

type Save = (endpoint:string, body:unknown)=>void
type FormProps = { products:Product[]; busy:boolean; save:Save }
export function StockForm({products,branches,branch,busy,save}:FormProps & {branches:Branch[];branch:Branch}) {
  const [kind,setKind] = useState('receipt')
  const [id] = useState(()=>crypto.randomUUID())
  const targets = branches.filter(b => b.canStock && b.id!==branch.id)
  return <form onSubmit={e=>{
    e.preventDefault()
    const data=new FormData(e.currentTarget)
    const productId = data.get('productId')
    const quantity = Number(data.get('quantity'))
    const note = data.get('note')
    if (kind === 'receipt') {
      save('/inventory/receipts', { id, branchId: branch.id, productId, quantity, note })
    } else if (kind === 'transfer') {
      save('/inventory/transfers', { id, branchId: branch.id, toBranchId: data.get('toBranchId'), productId, quantity, note })
    } else {
      save('/inventory/adjustments', { id, branchId: branch.id, productId, quantity, note })
    }
  }}>
    <label>Loại giao dịch<select value={kind} onChange={e=>setKind(e.target.value)}><option value="receipt">Nhập kho</option><option value="adjust">Điều chỉnh kiểm kê</option><option value="transfer" disabled={!targets.length}>Chuyển kho</option></select></label>
    <label>Sản phẩm<select name="productId" required>{products.map(p=><option key={p.id} value={p.id}>{p.sku} · {p.name}</option>)}</select></label>
    <label>{kind==='adjust'?'Chênh lệch tồn (+/−)':'Số lượng'}<input name="quantity" type="number" step="1" min={kind==='adjust'?undefined:1} required/></label>
    {kind==='transfer' && <label>Kho nhận<select name="toBranchId" required>{targets.map(b=><option key={b.id} value={b.id}>{b.name}</option>)}</select></label>}
    <label>Ghi chú<input name="note" required={kind==='adjust'} placeholder={kind==='adjust'?'Nhập lý do điều chỉnh':'Nếu có'}/></label>
    <button disabled={busy} className="primary">Ghi nhận giao dịch</button></form>
}
