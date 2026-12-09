import { useEffect, useState } from 'react'
import { api, message } from '../../services/api'
import type { Branch, Product } from '../../types/retail'
import { dayVN } from '../../utils/display'

type Day = { forecastDate: string; predictedUnits: number; p10: number | null; p90: number | null }
type Header = { asOf: string; modelVersion: string }
type Forecast = { header: Header; days: Day[] }
type Proposal = { id: string; status: string; quantity: number; reason: string; expectedOn: string | null }
const labels: Record<string,string> = { proposed:'Chờ duyệt', ordered:'Đang về', received:'Đã nhận', cancelled:'Đã hủy' }
const units = new Intl.NumberFormat('vi-VN', {maximumFractionDigits: 1})

export function DemandPanel({tenant, branch, product, onReceipt}:{
  tenant:string; branch:Branch; product:Product; onReceipt:()=>void
}) {
  const [forecast,setForecast] = useState<Forecast | null>(null)
  const [proposals,setProposals] = useState<Proposal[]>([])
  const [revision,refresh] = useState(0)
  const [loading,setLoading] = useState(true)
  const [busy,setBusy] = useState(false)
  const [error,setError] = useState('')
  const [notice,setNotice] = useState('')
  const [expected,setExpected] = useState(dayVN)
  const query = '?branchId='+branch.id+'&productId='+product.id
  useEffect(()=>{
    const ctl = new AbortController()
    const opts = {tenantId:tenant,signal:ctl.signal}
    async function read() {
      setLoading(true)
      const [headers,rows] = await Promise.all([
        api<Header[]>('/forecasts'+query,undefined,opts),
        api<Proposal[]>('/replenishments'+query,undefined,opts)
      ])
      const header = headers[0]
      const detail = header ? await api<Forecast>('/forecasts/'+product.id+'?'+new URLSearchParams({
        branchId:branch.id,asOf:header.asOf,modelVersion:header.modelVersion
      }),undefined,opts) : null
      if (!ctl.signal.aborted) {setForecast(detail);setProposals(rows)}
    }
    read().catch(e=>{if(!ctl.signal.aborted)setError(message(e))})
      .finally(()=>{if(!ctl.signal.aborted)setLoading(false)})
    return ()=>ctl.abort()
  },[tenant,branch.id,product.id,query,revision])
  async function submit(path:string,body:unknown,success:string,received=false) {
    setBusy(true);setError('');setNotice('')
    try {
      const result=await api<{proposals?:unknown[];series?:{productId:string}[]}>(path,body,{tenantId:tenant})
      if (result.proposals?.length === 0) setNotice('Tồn khả dụng và hàng đang về đã đủ cho kỳ dự báo.')
      else if (result.series && !result.series.some(s=>s.productId===product.id)) setNotice('SKU này chưa đủ lịch sử để dự báo.')
      else setNotice(success)
      refresh(v=>v+1)
      if(received) onReceipt()
    } catch(e){setError(message(e))} finally{setBusy(false)}
  }
  const disabled = busy || loading
  const days = forecast?.days.slice(0,7) ?? []
  return <div><p><strong>{product.name}</strong> · {product.sku} · {branch.name}</p>
    {error && <p role="alert">{error}</p>}{notice && <p className="notice" role="status">{notice}</p>}
    {loading ? <p>Đang đọc kết quả…</p> : days.length ? <>
      <h3>Nhu cầu {days.length} ngày · {units.format(days.reduce((sum,d)=>sum+d.predictedUnits,0))} đơn vị</h3>
      <div className="scroll"><table><thead><tr><th>Ngày</th><th>Dự báo</th><th>Khoảng P10–P90</th></tr></thead><tbody>
      {days.map(d=><tr key={d.forecastDate}><td>{d.forecastDate}</td><td>{units.format(d.predictedUnits)}</td>
        <td>{d.p10===null || d.p90===null ? '—' : units.format(d.p10)+' – '+units.format(d.p90)}</td></tr>)}</tbody></table></div>
    </> : <p>Chưa có dự báo đã lưu cho sản phẩm này.</p>}
    {branch.canStock && product.active && <div className="actions"><button disabled={disabled} onClick={()=>submit('/forecasts/generate',
      {branchId:branch.id,source:'postgres',horizonDays:7},'Đã cập nhật dự báo từ lịch sử bán hàng.')}>Cập nhật dự báo</button>
      <button disabled={disabled || proposals.some(p=>p.status==='proposed')} onClick={()=>submit('/replenishments/generate',
        {branchId:branch.id,productId:product.id,source:'postgres'},'Đã tạo đề xuất nhập hàng.')}>Tính đề xuất nhập</button></div>}
    {busy && <p role="status">Đang xử lý…</p>}
    <h3>Đề xuất nhập hàng</h3>
    {!loading && !proposals.length && <p>Chưa có đề xuất cho sản phẩm này.</p>}
    {proposals.map(p=><section key={p.id}><strong>{p.quantity} đơn vị · {labels[p.status]}</strong><p>{p.reason}</p>
      {p.expectedOn && <p>Ngày dự kiến nhận {p.expectedOn}</p>}
      {branch.canStock && p.status==='proposed' && <form onSubmit={e=>{e.preventDefault();submit('/replenishments/'+p.id+'/approve?branchId='+branch.id,{expectedOn:expected},'Đã duyệt đặt hàng.')}}>
        <label>Ngày dự kiến nhận<input type="date" required min={dayVN()} value={expected} onChange={e=>setExpected(e.target.value)}/></label>
        <button disabled={disabled}>Duyệt đặt hàng</button></form>}
      {branch.canStock && p.status==='ordered' && <button disabled={disabled} onClick={()=>submit('/replenishments/'+p.id+'/receive?branchId='+branch.id,{},'Đã ghi nhận nhập kho.',true)}>Xác nhận đã nhận đủ hàng</button>}
    </section>)}
  </div>
}
