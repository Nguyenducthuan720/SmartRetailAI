import { useState, useEffect } from 'react'
import { api, message } from '../services/api'
import { channels, statuses, dayVN, money } from '../utils/display'
import type { Branch, Order, Product, Revenue, Detail } from '../types/retail'
import { Dialog } from '../components/Dialog'
import { OrderForm } from '../features/orders/OrderForm'
import { StockForm } from '../features/inventory/StockForm'
import { DemandPanel } from '../features/inventory/DemandPanel'
import { Overview } from './Overview'

export function Workspace({tenant,branch,branches,screen,owner}:{tenant:string;branch:Branch;branches:Branch[];screen:string;owner:boolean}) {
  const [orders,setOrders] = useState<Order[]>([])
  const [products,setProducts] = useState<Product[]>([])
  const [revenue,setRevenue] = useState<Revenue[]>([])
  const [from,setFrom] = useState(dayVN().slice(0,7)+'-01')
  const [to,setTo] = useState(dayVN())
  const [detail,setDetail] = useState<Detail|null>(null)
  const [modal,setModal] = useState('')
  const [selected,setSelected] = useState<Product|null>(null)
  const [error,setError] = useState('')
  const [notice,setNotice] = useState('')
  const [busy,setBusy] = useState(false)
  const [loading,setLoading] = useState(true)
  const [revision,refresh] = useState(0)
  const [query,setQuery] = useState('')
  useEffect(()=>{
    if (screen==='Tổng quan') return
    const ctl=new AbortController()
    setLoading(true);setError('')
    const opts = { tenantId: tenant, signal: ctl.signal }
    const get=<T,>(path:string)=>api<T>(path,undefined,opts)
    Promise.all([
      get<Product[]>('/inventory?branchId='+branch.id),
      get<Order[]>('/orders?branchId='+branch.id),
      screen==='Doanh thu' && from && to
        ? get<Revenue[]>('/reports/sales?branchId='+branch.id+'&from='+from+'&to='+to)
        : Promise.resolve([] as Revenue[])
    ])
      .then(([p,o,r])=>{if(!ctl.signal.aborted){setProducts(p);setOrders(o);setRevenue(r)}})
      .catch(e=>{if(!ctl.signal.aborted){setError(message(e));setRevenue([])}})
      .finally(()=>{if(!ctl.signal.aborted)setLoading(false)})
    return ()=>ctl.abort()
  },[tenant,branch.id,screen,revision,from,to])
  useEffect(()=>{setModal('');setQuery('');setNotice('')},[screen])
  function open(name:string){setError('');setNotice('');setModal(name)}
  async function act(path:string,body:unknown){
    setError('');setNotice('');setBusy(true)
    try {
      const result=await api<{created?:number;duplicates?:number}|undefined>(path,body,{tenantId:tenant})
      setNotice(result?.created!==undefined ? 'Đã tạo '+result.created+' đơn nháp · '+result.duplicates+' đơn trùng.' : 'Đã lưu giao dịch.')
      setModal('');refresh(v=>v+1)
    }catch(e){setError(message(e))}finally{setBusy(false)}
  }
  async function inspect(id:string){
    setBusy(true);setError('')
    try{setDetail(await api<Detail>('/orders/'+id+'?branchId='+branch.id,undefined,{tenantId:tenant}));open('detail')}
    catch(e){setError(message(e))}finally{setBusy(false)}
  }
  const shownOrders=orders.filter(o=>(o.id+' '+(o.externalRef||'')+' '+channels[o.channel]+' '+statuses[o.status]).toLowerCase().includes(query.toLowerCase()))
  const shownProducts=products.filter(p=>(p.name+' '+p.sku).toLowerCase().includes(query.toLowerCase()))
  const isOrders=screen==='Đơn hàng', isStock=screen==='Tồn kho'
  const modalTitles:Record<string,string>={order:'Tạo đơn nháp',csv:'Nhập đơn từ CSV',stock:'Giao dịch kho',detail:'Chi tiết đơn',demand:'Dự báo và nhập hàng',product:'Tạo sản phẩm'}
  return <section className="workspace">
    {screen==='Tổng quan' ? <>
      {error && !modal && <p role="alert">{error}</p>}
      {notice && <p className="notice" role="status">{notice}</p>}
      <Overview tenant={tenant} branch={branch} revision={revision} busy={busy} inspect={inspect}
        inspectStock={(product,action)=>{setSelected(product);open(action)}}/>
    </> : <><div className="heading"><h1>{screen}</h1><div className="actions">
    {isOrders && branch.canSell && <><button onClick={()=>open('csv')}>Nhập CSV</button><button className="primary" onClick={()=>open('order')}>+ Tạo đơn</button></>}
    {isStock && owner && <button onClick={()=>open('product')}>Tạo sản phẩm</button>}
    {isStock && branch.canStock && <button className="primary" onClick={()=>open('stock')}>+ Giao dịch kho</button>}</div></div>
    {notice && <p className="notice" role="status">{notice}</p>}{error && !modal && <p role="alert">{error}</p>}
    <div className="panel"><div className="tools">{isOrders || isStock ?
      <input type="search" aria-label="Tìm kiếm" placeholder={isOrders?'Tìm mã đơn, kênh hoặc trạng thái':'Tìm theo tên hoặc SKU'} value={query} onChange={e=>setQuery(e.target.value)}/> :
      <div className="pair"><label>Từ ngày<input type="date" required value={from} onChange={e=>setFrom(e.target.value)}/></label><label>Đến ngày<input type="date" required value={to} onChange={e=>setTo(e.target.value)}/></label></div>}
      <button disabled={loading || busy} onClick={()=>refresh(v=>v+1)}>Làm mới</button></div>
    {loading ? <p className="empty">Đang tải…</p> : <div className="scroll"><table>
    {isOrders ? <><thead><tr>{['Mã đơn','Kênh bán','Trạng thái','Giá trị',''].map(k=><th key={k}>{k}</th>)}</tr></thead><tbody>{shownOrders.map(o=><tr key={o.id}>
      <td><strong>{o.externalRef||o.id.slice(0,8).toUpperCase()}</strong><small>{new Date(o.createdAt).toLocaleString('vi-VN',{timeZone:'Asia/Ho_Chi_Minh'})}</small></td>
      <td>{channels[o.channel]}</td><td><span className={'state '+o.status}>{statuses[o.status]}</span></td><td>{money(o.total)}</td>
      <td><button disabled={busy} onClick={()=>inspect(o.id)}>Chi tiết</button></td></tr>)}</tbody></> :
    isStock ? <><thead><tr>{['Sản phẩm','Tồn thực tế','Đang giữ','Có thể bán',''].map(k=><th key={k}>{k}</th>)}</tr></thead><tbody>{shownProducts.map(p=><tr key={p.id}>
      <td><strong>{p.name}</strong><small>{p.sku}</small></td><td>{p.onHand}</td><td>{p.reserved}</td><td><b>{p.available}</b></td>
      <td><button onClick={()=>{setSelected(p);open('demand')}}>Dự báo và nhập hàng</button></td></tr>)}</tbody></> :
    <><thead><tr>{['Ngày xuất','Kênh bán','Đơn đã xuất','Doanh thu'].map(k=><th key={k}>{k}</th>)}</tr></thead><tbody>{revenue.map(r=><tr key={r.day+r.channel}><td>{r.day}</td><td>{channels[r.channel]}</td><td>{r.orders}</td><td>{money(r.total)}</td></tr>)}</tbody>
    {revenue.length>0 && <tfoot><tr><th colSpan={3}>Tổng kỳ</th><td>{money(revenue.reduce((s,r)=>s+r.total,0))}</td></tr></tfoot>}</>}
    </table>{!(isOrders?shownOrders.length:isStock?shownProducts.length:revenue.length) && <p className="empty">{isOrders?'Chưa có đơn hàng phù hợp.':isStock?'Chưa có sản phẩm phù hợp.':'Chưa có doanh thu trong kỳ.'}</p>}</div>}</div>
    </>}
    {modal && <Dialog title={modalTitles[modal]} busy={busy} close={()=>{setModal('');setError('')}}>
    {error && <p role="alert">{error}</p>}
    {modal==='demand' && selected && <DemandPanel tenant={tenant} branch={branch} product={selected} onReceipt={()=>refresh(v=>v+1)}/>}
    {modal==='product' && <form onSubmit={e=>{e.preventDefault();act('/products',{...Object.fromEntries(new FormData(e.currentTarget)),isActive:true})}}>
      <label>Mã SKU<input name="sku" required/></label><label>Tên sản phẩm<input name="name" required/></label>
      <button disabled={busy} className="primary">Lưu sản phẩm</button></form>}
    {modal==='order' && <OrderForm branchId={branch.id} products={products} save={act} busy={busy}/>}
    {modal==='stock' && <StockForm products={screen==='Tổng quan' && selected ? [selected] : products} branch={branch} branches={branches} save={act} busy={busy}/>}
    {modal==='csv' && <form onSubmit={async e=>{e.preventDefault();const f=new FormData(e.currentTarget).get('file');if(f instanceof File){try{await act('/orders/import',{branchId:branch.id,csv:await f.text()})}catch(err){setError(message(err))}}}}>
      <label>Tệp CSV (UTF-8)<input type="file" name="file" accept=".csv,text/csv" required/></label><p className="hint">Thứ tự cột</p>
      <code>channel,external_ref,sku,quantity,unit_price</code><button disabled={busy} className="primary">Nhập đơn nháp</button></form>}
    {modal==='detail' && detail && <><p>{detail.order.externalRef||detail.order.id} · {channels[detail.order.channel]} · {statuses[detail.order.status]}</p>
      <ul className="items">{detail.lines.map(l=><li key={l.sku}><div><strong>{l.name}</strong><small>{l.quantity} × {money(l.unitPrice)}</small></div>{money(l.quantity*l.unitPrice)}</li>)}</ul>
      <div className="actions"><strong>Tổng {money(detail.order.total)}</strong></div>
      <div className="actions">{['draft','confirmed'].includes(detail.order.status) && branch.canSell && <button disabled={busy} onClick={()=>act('/orders/'+detail.order.id+'/cancel?branchId='+branch.id,{})}>Hủy đơn</button>}
      {detail.order.status==='draft' && branch.canSell && <button disabled={busy} className="primary" onClick={()=>act('/orders/'+detail.order.id+'/confirm?branchId='+branch.id,{})}>Xác nhận giữ hàng</button>}
      {detail.order.status==='confirmed' && branch.canStock && <button disabled={busy} className="primary" onClick={()=>act('/orders/'+detail.order.id+'/ship?branchId='+branch.id,{})}>Xuất kho</button>}</div></>}
    </Dialog>}
  </section>
}
