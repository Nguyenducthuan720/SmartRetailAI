import { useState, type FormEvent } from 'react'
import type { Product } from '../../types/retail'
import { channels, money } from '../../utils/display'

type Save = (endpoint:string, body:unknown)=>void
type FormProps = { branchId:string; products:Product[]; busy:boolean; save:Save }
export function OrderForm({branchId,products,busy,save}:FormProps) {
  const active = products.filter(p => p.active)
  const blank = () => ({key:crypto.randomUUID(),productId:'',quantity:'1',unitPrice:''})
  const [id] = useState(() => crypto.randomUUID())
  const [lines,setLines] = useState([blank()])
  function change(i:number,k:'productId'|'quantity'|'unitPrice',value:string) {
    setLines(rows => rows.map((r,n) => n===i ? {...r,[k]:value}:r))
  }
  function submit(e:FormEvent<HTMLFormElement>) {
    e.preventDefault()
    const data = new FormData(e.currentTarget)
    save('/orders',{id,branchId,channel:data.get('channel'),externalRef:data.get('reference'),lines:lines.map(l => ({
      productId:l.productId,quantity:Number(l.quantity),unitPrice:Number(l.unitPrice)}))})
  }
  return <form onSubmit={submit}><div className="pair"><label>Kênh bán<select name="channel">{Object.entries(channels).map(([id,name]) => <option key={id} value={id}>{name}</option>)}</select></label>
    <label>Mã đơn gốc<input name="reference" placeholder="Nếu có"/></label></div>
    {lines.map((l,i) => <fieldset key={l.key}><legend>Dòng hàng {i+1}</legend>
      <label>Sản phẩm<select value={l.productId} required onChange={e=>change(i,'productId',e.target.value)}><option value="">Chọn SKU</option>{active.map(p=><option key={p.id} disabled={lines.some((r,n)=>n!==i && r.productId===p.id)} value={p.id}>{p.sku} · {p.name} · còn {p.available}</option>)}</select></label>
      <div className="pair"><label>Số lượng<input type="number" min="1" step="1" required value={l.quantity} onChange={e=>change(i,'quantity',e.target.value)}/></label>
      <label>Đơn giá (₫)<input type="number" min="0" step="0.01" required value={l.unitPrice} onChange={e=>change(i,'unitPrice',e.target.value)}/></label></div>
      {lines.length>1 && <button type="button" onClick={()=>setLines(lines.filter((_,n)=>n!==i))}>Bỏ dòng hàng</button>}</fieldset>)}
    <div className="actions"><button type="button" disabled={lines.length>=active.length} onClick={()=>setLines([...lines,blank()])}>+ Thêm dòng</button>
      <strong>{money(lines.reduce((s,l)=>s+Number(l.quantity)*Number(l.unitPrice),0))}</strong></div>
    <button className="primary" disabled={busy || !active.length}>Lưu đơn nháp</button></form>
}
