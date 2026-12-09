import { useEffect, useState } from 'react'
import { api, message } from '../services/api'
import type { Branch, Order, Product, Revenue } from '../types/retail'
import { channels, dayVN, money } from '../utils/display'
import '../assets/overview.css'

type Queue = {total:number; pageSize:number; items:Order[]}
type Snapshot = {sales:Revenue[]; products:Product[]; queue:Queue}
type Props = {
  tenant:string; branch:Branch; revision:number; busy:boolean
  inspect:(id:string)=>void
  inspectStock:(product:Product,action:'demand'|'stock')=>void
}
const formatDay = (day:string) => day.slice(8)+'/'+day.slice(5,7)
function weekEnding(today:string) {
  const end = Date.parse(today+'T00:00:00Z')
  return Array.from({length:7},(_,i)=>new Date(end-(6-i)*86400000).toISOString().slice(0,10))
}
function Pages({page,count,select}:{page:number;count:number;select:(page:number)=>void}) {
  return count>1 && <div className="ov-pages"><button disabled={page<=1} onClick={()=>select(page-1)}>Trước</button>
    <span>Trang {page}/{count}</span><button disabled={page>=count} onClick={()=>select(page+1)}>Sau</button></div>
}

export function Overview({tenant,branch,revision,busy,inspect,inspectStock}:Props) {
  const [today,setToday] = useState(dayVN)
  const [selectedDay,setSelectedDay] = useState('')
  const [page,setPage] = useState(1)
  const [stockPage,setStockPage] = useState(1)
  const [threshold,setThreshold] = useState(5)
  const [version,refresh] = useState(0)
  const [snapshot,setSnapshot] = useState<Snapshot|null>(null)
  const [error,setError] = useState('')
  const [loading,setLoading] = useState(true)
  useEffect(()=>{
    const id = window.setInterval(()=>setToday(dayVN()),30000)
    return ()=>window.clearInterval(id)
  },[])
  useEffect(()=>{
    const ctl = new AbortController()
    const opts = {tenantId:tenant,signal:ctl.signal}
    const branchQuery = '?branchId='+branch.id
    setLoading(true);setError('')
    Promise.all([
      api<Revenue[]>('/reports/sales'+branchQuery+'&from='+weekEnding(today)[0]+'&to='+today,undefined,opts),
      api<Product[]>('/inventory'+branchQuery,undefined,opts),
      api<Queue>('/orders/dispatch-queue'+branchQuery+'&page='+page,undefined,opts)
    ]).then(([sales,products,queue])=>{
      if(ctl.signal.aborted) return
      if(page>1 && !queue.items.length) {
        setPage(Math.min(page-1,Math.max(1,Math.ceil(queue.total/queue.pageSize))))
        return
      }
      setSnapshot({sales,products,queue})
    }).catch(e=>{if(!ctl.signal.aborted){setSnapshot(null);setError(message(e))}})
      .finally(()=>{if(!ctl.signal.aborted)setLoading(false)})
    return ()=>ctl.abort()
  },[tenant,branch.id,today,revision,version,page])

  const heading = <div className="heading"><div><p className="ov-date">{branch.name} · {formatDay(today)}/{today.slice(0,4)}</p>
    <h1>Tổng quan</h1></div><button disabled={loading} onClick={()=>refresh(n=>n+1)}>Làm mới</button></div>
  if(error) return <>{heading}<p role="alert">{error}</p></>
  if(loading || !snapshot) return <>{heading}<p role="status">Đang tải số liệu chi nhánh…</p></>
  const {sales,products,queue} = snapshot
  const days = weekEnding(today).map(day=>{
    const rows = sales.filter(row=>row.day===day)
    return {day,total:rows.reduce((sum,row)=>sum+row.total,0),orders:rows.reduce((sum,row)=>sum+row.orders,0),rows}
  })
  const current = days[6]
  const activeDay = days.find(d=>d.day===selectedDay) ?? current
  const peak = Math.max(1,...days.map(d=>d.total))
  const alerts = products.filter(p=>p.active && p.available<=threshold)
    .sort((a,b)=>a.available-b.available || a.sku.localeCompare(b.sku,'vi'))
  const stockPages = Math.max(1,Math.ceil(alerts.length/5))
  const stockCurrent = Math.min(stockPage,stockPages)
  const stockRows = alerts.slice((stockCurrent-1)*5,stockCurrent*5)
  return <div className="overview">{heading}
    <div className="ov-kpis">
      <div className="ov-kpi ov-feature"><span>Doanh thu hôm nay</span><strong>{money(current.total)}</strong><small>{current.orders} đơn đã xuất kho</small></div>
      <a className="ov-kpi" href="#dispatch-queue"><span>Đơn chờ xuất</span><strong>{queue.total}</strong><small>Xem hàng chờ ↓</small></a>
      <a className="ov-kpi" href="#stock-alerts"><span>Sản phẩm cần kiểm tra</span><strong>{alerts.length}</strong><small>Tồn khả dụng ≤ {threshold} đơn vị ↓</small></a>
    </div>
    <div className="ov-trends">
      <section className="panel ov-card"><div className="ov-title"><h2>Doanh thu 7 ngày</h2><span>{formatDay(days[0].day)} – {formatDay(today)}</span></div>
        <div className="ov-chart" aria-label="Chọn ngày để xem doanh thu theo kênh">{days.map(d=>
          <button key={d.day} className="ov-bar" aria-pressed={d.day===activeDay.day}
            aria-label={formatDay(d.day)+', '+money(d.total)} title={money(d.total)} onClick={()=>setSelectedDay(d.day)}>
            <span className="ov-track"><i style={{height:Math.max(2,d.total/peak*100)+'%'}}/></span>
            <span>{formatDay(d.day)}</span></button>)}</div>
      </section>
      <section className="panel ov-card"><div className="ov-title"><h2>Kênh bán</h2><span>{formatDay(activeDay.day)}</span></div>
        <strong className="ov-day-total">{money(activeDay.total)}</strong>
        {!activeDay.rows.length ? <p>Chưa có đơn xuất kho trong ngày này.</p> :
          <ul className="ov-channels">{[...activeDay.rows].sort((a,b)=>b.total-a.total).map(row=>
            <li key={row.channel}><span>{channels[row.channel]} <small>{row.orders} đơn</small></span><strong>{money(row.total)}</strong></li>)}</ul>}
      </section>
    </div>
    <section className="panel ov-list" id="dispatch-queue"><div className="ov-title"><h2>Đơn chờ xuất kho</h2><span>Đơn cũ nhất trước</span></div>
      {queue.items.length ? <><div className="scroll"><table><thead><tr><th>Mã đơn</th><th>Ngày tạo</th><th>Kênh bán</th><th>Giá trị</th><th></th></tr></thead>
        <tbody>{queue.items.map(o=><tr key={o.id}><td><strong>{o.externalRef || o.id.slice(0,8).toUpperCase()}</strong></td>
          <td>{new Date(o.createdAt).toLocaleString('vi-VN',{timeZone:'Asia/Ho_Chi_Minh',dateStyle:'short',timeStyle:'short'})}</td>
          <td>{channels[o.channel]}</td><td>{money(o.total)}</td><td><button disabled={busy} onClick={()=>inspect(o.id)}>Mở đơn</button></td></tr>)}</tbody></table></div>
        <Pages page={page} count={Math.ceil(queue.total/queue.pageSize)} select={setPage}/></> :
        <p className="empty">Chi nhánh hiện không có đơn đang giữ hàng chờ xuất.</p>}
    </section>
    <section className="panel ov-list" id="stock-alerts"><div className="ov-title"><h2>Cảnh báo tồn kho</h2>
      <label>Ngưỡng khả dụng<select value={threshold} onChange={e=>{setThreshold(Number(e.target.value));setStockPage(1)}}>
        {[0,3,5,10].map(n=><option key={n} value={n}>{n===0?'Hết hàng':'≤ '+n+' đơn vị'}</option>)}</select></label></div>
      {alerts.length ? <><div className="scroll"><table><thead><tr><th>Sản phẩm</th><th>Đang giữ</th><th>Có thể bán</th><th>Xử lý</th></tr></thead>
        <tbody>{stockRows.map(p=><tr key={p.id}><td><strong>{p.name}</strong><small>{p.sku}</small></td><td>{p.reserved}</td>
          <td><span className={'ov-qty '+(p.available===0?'zero':'')}>{p.available===0?'Hết hàng':p.available}</span></td>
          <td><div className="ov-actions"><button onClick={()=>inspectStock(p,'demand')}>Xem dự báo</button>
            {branch.canStock && <button onClick={()=>inspectStock(p,'stock')}>Nhập kho</button>}</div></td></tr>)}</tbody></table></div>
        <Pages page={stockCurrent} count={stockPages} select={setStockPage}/></> :
        <p className="empty">{products.length?'Không có sản phẩm đang kinh doanh dưới hoặc bằng ngưỡng đã chọn.':'Chi nhánh chưa có sản phẩm để theo dõi.'}</p>}
    </section>
  </div>
}
