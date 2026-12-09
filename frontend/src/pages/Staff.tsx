import { useEffect, useState, type FormEvent } from 'react'
import { Dialog } from '../components/Dialog'
import { api, message } from '../services/api'
import type { Branch } from '../types/retail'

type Grant = {branchId:string; canSell:boolean; canStock:boolean}
type Member = {subject:string; email:string; isOwner:boolean; branches:Grant[]}

export function Staff({tenant,branch}:{tenant:string;branch:Branch}) {
  const [rows,setRows] = useState<Member[]>([])
  const [loading,setLoading] = useState(true)
  const [revision,refresh] = useState(0)
  const [loadError,setLoadError] = useState('')
  const [error,setError] = useState('')
  const [notice,setNotice] = useState('')
  const [mode,setMode] = useState<''|'add'|'edit'|'revoke'>('')
  const [email,setEmail] = useState('')
  const [sell,setSell] = useState(false)
  const [stock,setStock] = useState(false)
  const [busy,setBusy] = useState(false)

  useEffect(()=>{
    const ctl = new AbortController()
    setLoading(true);setLoadError('')
    api<Member[]>('/tenants/members',undefined,{tenantId:tenant,signal:ctl.signal})
      .then(data=>{if(!ctl.signal.aborted)setRows(data)})
      .catch(e=>{if(!ctl.signal.aborted)setLoadError(message(e))})
      .finally(()=>{if(!ctl.signal.aborted)setLoading(false)})
    return ()=>ctl.abort()
  },[tenant,revision])

  function edit(member?:Member,revoke=false) {
    const grant = member?.branches.find(g=>g.branchId===branch.id)
    setEmail(member?.email || '')
    setSell(grant?.canSell ?? false);setStock(grant?.canStock ?? false)
    setError('');setNotice('')
    setMode(revoke?'revoke':member?'edit':'add')
  }
  async function save(e:FormEvent) {
    e.preventDefault()
    const revoke = mode==='revoke'
    if(!revoke && !sell && !stock){setError('Chọn ít nhất một quyền cho nhân viên.');return}
    const address=email.trim()
    if(mode==='add' && rows.some(r=>r.email.toLowerCase()===address.toLowerCase() &&
      (r.isOwner || r.branches.some(g=>g.branchId===branch.id)))) {
      setError('Tài khoản đã có quyền tại chi nhánh. Chọn nhân viên trong danh sách để sửa quyền.');return
    }
    setBusy(true);setError('')
    try {
      await api('/tenants/members',{email:address,branchId:branch.id,canSell:!revoke && sell,canStock:!revoke && stock},{tenantId:tenant})
      setMode('');setNotice((revoke?'Đã thu hồi quyền của ':'Đã lưu quyền của ')+address+' tại '+branch.name+'.')
      refresh(v=>v+1)
    } catch(err){setError(message(err))} finally{setBusy(false)}
  }
  return <section className="workspace">
    <div className="heading"><div><p className="ov-date">{branch.name}</p><h1>Nhân viên</h1></div>
      <button className="primary" disabled={loading || !!loadError} onClick={()=>edit()}>Cấp quyền chi nhánh</button></div>
    {notice && <p className="notice" role="status">{notice}</p>}
    {loadError ? <p role="alert">{loadError} <button onClick={()=>refresh(n=>n+1)}>Thử lại</button></p> :
      loading ? <p role="status">Đang tải nhân viên…</p> :
      <div className="panel scroll"><table><thead><tr><th>Tài khoản doanh nghiệp</th><th>Quyền tại {branch.name}</th><th>Thao tác</th></tr></thead>
        <tbody>{rows.map(member=>{
          const grant=member.branches.find(g=>g.branchId===branch.id)
          const rights=[grant?.canSell && 'Bán hàng',grant?.canStock && 'Quản lý kho'].filter(Boolean).join(' · ')
          return <tr key={member.subject}><td><strong>{member.email}</strong></td>
            <td>{member.isOwner?'Chủ doanh nghiệp':rights || 'Chưa cấp quyền'}</td><td>
              {!member.isOwner && <div className="ov-actions"><button onClick={()=>edit(member)}>{grant?'Sửa quyền':'Cấp quyền'}</button>
                {grant && <button onClick={()=>edit(member,true)}>Thu hồi</button>}</div>}
            </td></tr>
        })}</tbody></table></div>}
    {mode && <Dialog title={mode==='revoke'?'Thu hồi quyền chi nhánh':'Phân quyền nhân viên'} close={()=>setMode('')} busy={busy}>
      <form onSubmit={save}>
        {mode==='revoke'? <p>Thu hồi quyền của <strong>{email}</strong> tại <strong>{branch.name}</strong>?</p> :
          <><label>Email tài khoản đã đăng ký<input type="email" autoFocus required maxLength={256} value={email} readOnly={mode==='edit'} onChange={e=>setEmail(e.target.value)}/></label>
          <fieldset className="staff-rights"><legend>Quyền tại {branch.name}</legend>
            <label><input type="checkbox" checked={sell} onChange={e=>setSell(e.target.checked)}/> Bán hàng</label>
            <small>Tạo đơn, xác nhận giữ hàng và hủy đơn.</small>
            <label><input type="checkbox" checked={stock} onChange={e=>setStock(e.target.checked)}/> Quản lý kho</label>
            <small>Nhập kho, kiểm kê, chuyển kho và xuất đơn đã xác nhận.</small>
          </fieldset></>}
        {error && <p role="alert">{error}</p>}
        <button className="primary" disabled={busy}>{mode==='revoke'?'Xác nhận thu hồi':'Lưu quyền'}</button>
      </form></Dialog>}
  </section>
}
